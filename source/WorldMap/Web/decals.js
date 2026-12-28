// Decals are authored projection volumes, not freestanding planes. All output
// geometry is owned here; receiver geometry/textures remain owned by streaming.
import {DecalProjectionWorkers} from './decal-projection-pool.js';
import {coalesceProjectedDecalGroups,projectedDrawMaterial} from './decal-group-coalescing.js';
import {indexProjectedFaces,projectedDrawGeometry} from './decal-projection-data.js';
const indexes=new WeakMap();
let receiverToken=0;
const finite=(v,f=0)=>Number.isFinite(+v)?+v:f;
const signed=v=>{const n=finite(v,1);return Math.sign(n||1)*Math.max(.0001,Math.min(512,Math.abs(n)))};
const pause=()=>new Promise(resolve=>setTimeout(resolve,0));

export function decalProjector(T,item,heightScale=1){
 const p=item.position||{},r=item.rotation||{},s=item.scale||{},relief=Math.max(.0001,finite(heightScale,1));
 const q=new T.Quaternion(finite(r.x),finite(r.z),-finite(r.y),finite(r.w,1)).normalize();
 // Build in native metres, then apply the same vertical relief as receivers.
 const matrix=new T.Matrix4().compose(new T.Vector3(finite(p.x),finite(p.z),-finite(p.y)),q,new T.Vector3(signed(s.x),signed(s.z),signed(s.y)));
 matrix.premultiply(new T.Matrix4().makeScale(1,relief,1));
 return {matrix,inverse:matrix.clone().invert(),bounds:new T.Box3(new T.Vector3(-.5,-.5,-.5),new T.Vector3(.5,.5,.5)).applyMatrix4(matrix)};
}

function effectiveVisible(mesh){for(let p=mesh;p;p=p.parent)if(!p.visible)return false;return true}
function receives(mesh){
 const d=mesh.userData||{},m=mesh.material;
 if(!mesh.isMesh||!effectiveVisible(mesh)||Array.isArray(m)||!m||m.visible===false)return false;
 if(excludedReceiver(mesh))return false;
 // Glass/water do not supply an opaque receiving surface. Faded ordinary
 // objects and real alpha-tested cutouts do; their coverage is retained below.
 return !/BLEND/.test(m.userData?.scraplabRenderMode||'')&&!(m.transparent&&!m.alphaTest&&m.depthWrite===false&&!m.userData?.scraplabAssetFadeBase?.depthWrite);
}

export function collectDecalReceivers(system,updateMatrices=true){
 const T=system.THREE,result=[],meshes=[],owners=new WeakMap();
 for(const parent of [system.terrain?.surface,system.terrain?.closeSurface])if(parent){if(updateMatrices)parent.updateWorldMatrix(true,true);meshes.push(...parent.children)}
 for(const chunk of system.chunks?.values()||[])if(!chunk.disposed&&chunk.group?.visible){if(updateMatrices)chunk.group.updateWorldMatrix(true,true);for(const mesh of chunk.meshes){meshes.push(mesh);owners.set(mesh,chunk)}}
 for(const mesh of meshes){
  if(!receives(mesh))continue;
  const g=mesh.geometry;if(!g?.getAttribute('position')?.count)continue;
  if(!g.boundingBox)g.computeBoundingBox();
  const instance=new T.Matrix4(),count=mesh.isInstancedMesh?mesh.count:1;
  for(let i=0;i<count;i++){
   const matrix=mesh.matrixWorld.clone();if(mesh.isInstancedMesh){mesh.getMatrixAt(i,instance);matrix.multiply(instance)}
   if(Math.abs(matrix.determinant())<1e-12)continue;
   result.push({mesh,chunk:owners.get(mesh),geometry:g,material:mesh.material,matrix,inverse:matrix.clone().invert(),bounds:g.boundingBox.clone().applyMatrix4(matrix),key:`${mesh.id}:${i}`});
  }
 }
 return result;
}

// One snapshot of the current receiving surfaces serves every decal batch.
// Use the same query/signature for first publication and subsequent refreshes.
export function decalReceiverIndex(T,receivers){
 const grid=new Map(),large=[];
 for(const r of receivers){
  r.signature=receiverSignature(r);
  const x0=Math.floor(r.bounds.min.x/32),x1=Math.floor(r.bounds.max.x/32),z0=Math.floor(r.bounds.min.z/32),z1=Math.floor(r.bounds.max.z/32);
  if((x1-x0+1)*(z1-z0+1)>64){large.push(r);continue}
  for(let z=z0;z<=z1;z++)for(let x=x0;x<=x1;x++){const key=`${x},${z}`;if(!grid.has(key))grid.set(key,[]);grid.get(key).push(r)}
 }
 return {query(items,heightScale=1){
  const candidates=new Set();
  for(const item of items){
   const b=decalProjector(T,item,heightScale).bounds,x0=Math.floor(b.min.x/32),x1=Math.floor(b.max.x/32),z0=Math.floor(b.min.z/32),z1=Math.floor(b.max.z/32);
   // Huge authored projectors must not enumerate millions of empty bins.
   if((x1-x0+1)*(z1-z0+1)>grid.size){for(const r of receivers)if(r.bounds.intersectsBox(b))candidates.add(r);continue}
   for(const r of large)if(r.bounds.intersectsBox(b))candidates.add(r);
   for(let z=z0;z<=z1;z++)for(let x=x0;x<=x1;x++)for(const r of grid.get(`${x},${z}`)||[])if(r.bounds.intersectsBox(b))candidates.add(r);
  }
  const nearby=[...candidates].sort((a,b)=>a.key.localeCompare(b.key));
  return {receivers:nearby,signature:`${heightScale}|${nearby.map(r=>r.signature).join(';')}`};
 }};
}

// Cache a local-space 3D triangle grid per geometry/draw range. Large triangles
// go into one overflow list rather than being duplicated across thousands of bins.
function triangleIndex(T,g){
 const p=g.getAttribute('position'),ix=g.index,start=Math.max(0,g.drawRange.start||0),end=Math.min(ix?ix.count:p.count,start+g.drawRange.count),key=`${p.version}|${ix?.version}|${start}|${end}`;
 let cached=indexes.get(g);if(cached?.key===key)return cached;
 if(!g.boundingBox)g.computeBoundingBox();const box=g.boundingBox,size=box.getSize(new T.Vector3()),step=Math.max(size.x,size.y,size.z,.001)/16;
 const cell=(value,axis)=>Math.max(0,Math.min(15,Math.floor((value-box.min[axis])/step)));
 const grid=new Map(),overflow=[],v=new T.Vector3(),tri=new T.Box3();
 for(let offset=start;offset+2<end;offset+=3){
  tri.makeEmpty();for(let j=0;j<3;j++)tri.expandByPoint(v.fromBufferAttribute(p,ix?ix.getX(offset+j):offset+j));
  const x0=cell(tri.min.x,'x'),x1=cell(tri.max.x,'x'),y0=cell(tri.min.y,'y'),y1=cell(tri.max.y,'y'),z0=cell(tri.min.z,'z'),z1=cell(tri.max.z,'z');
  if((x1-x0+1)*(y1-y0+1)*(z1-z0+1)>64){overflow.push(offset);continue}
  for(let z=z0;z<=z1;z++)for(let y=y0;y<=y1;y++)for(let x=x0;x<=x1;x++){const k=x+16*y+256*z;if(!grid.has(k))grid.set(k,[]);grid.get(k).push(offset)}
 }
 // Many decals cover a whole small mesh. Keep the exact traversal order
 // for such hits, including large faces first. For partial boxes a 16-bit
 // mask at each level visits only occupied cells in ascending Z, Y, X.
 const rows=new Uint16Array(16),columns=new Uint16Array(256);
 let slabs=0,whole=null;
 for(const k of grid.keys()){
  const z=k>>8,y=(k>>4)&15;
  slabs|=1<<z;rows[z]|=1<<y;columns[k>>4]|=1<<(k&15);
 }
 const mx=cell(box.max.x,'x'),my=cell(box.max.y,'y'),mz=cell(box.max.z,'z');
 // Only the stamps are shared. A caller can yield while consuming the list.
 const stamps=new Uint32Array(Math.max(0,Math.ceil((end-start)/3)));
 let serial=0;
 cached={key,query(bounds,found){
  const x0=cell(bounds.min.x,'x'),x1=cell(bounds.max.x,'x'),y0=cell(bounds.min.y,'y'),y1=cell(bounds.max.y,'y'),z0=cell(bounds.min.z,'z'),z1=cell(bounds.max.z,'z');
  const all=x0+y0+z0===0&&x1>=mx&&y1>=my&&z1>=mz;
  if(all&&whole)return whole;
  if(++serial>0xffffffff){stamps.fill(0);serial=1}
  let count=0;
  for(let i=0;i<overflow.length;i++)found[count++]=overflow[i];
  const ys=(2<<y1)-(1<<y0),xs=(2<<x1)-(1<<x0);
  for(let zs=slabs&((2<<z1)-(1<<z0));zs;zs&=zs-1){
   const z=31-Math.clz32(zs&-zs);
   for(let yr=rows[z]&ys;yr;yr&=yr-1){
    const row=(z<<4)+(31-Math.clz32(yr&-yr));
    for(let xr=columns[row]&xs;xr;xr&=xr-1){
     const list=grid.get((row<<4)+(31-Math.clz32(xr&-xr)));
     for(let i=0;i<list.length;i++){
      const offset=list[i],index=(offset-start)/3;
      if(stamps[index]!==serial){stamps[index]=serial;found[count++]=offset}
     }
    }
   }
  }
  found.length=count;
  if(all)whole=Uint32Array.from(found);
  return found
 }};
 indexes.set(g,cached);return cached;
}

// A triangle clipped against a box can have up to nine corners. Reuse two
// polygons per job. Preserve Three's double precision and plane order.
const clipAxes=['x','y','z'];
function polygon(T){
 return Array.from({length:12},()=>({p:new T.Vector3(),uv:new T.Vector2(),maskUv:new T.Vector2()}))
}
function readCorner(v,i,p,uv,maskUv,transform){
 const pos=v.p.fromBufferAttribute(p,i).applyMatrix4(transform);
 if(uv)v.uv.fromBufferAttribute(uv,i);else v.uv.set(0,0);
 if(maskUv)v.maskUv.fromBufferAttribute(maskUv,i);else v.maskUv.set(0,0);
 return ((-pos.x-.5>1e-8)?1:0)|((pos.x-.5>1e-8)?2:0)|
        ((-pos.y-.5>1e-8)?4:0)|((pos.y-.5>1e-8)?8:0)|
        ((-pos.z-.5>1e-8)?16:0)|((pos.z-.5>1e-8)?32:0)
}
function clip(source,result,n,axis,sign){
 let length=0;
 for(let i=0;i<n;i++){
  const a=source[i],b=source[i+1===n?0:i+1];
  const da=sign*a.p[axis]-.5,db=sign*b.p[axis]-.5,inside=da<=1e-8;
  if(inside){
   const v=result[length++];v.p.copy(a.p);v.uv.copy(a.uv);v.maskUv.copy(a.maskUv);
  }
  if(inside!==(db<=1e-8)){
   const v=result[length++],t=da/(da-db);
   v.p.copy(a.p).lerp(b.p,t);v.uv.copy(a.uv).lerp(b.uv,t);v.maskUv.copy(a.maskUv).lerp(b.maskUv,t);
  }
 }
 return length
}
function maskKey(m){return m.alphaTest>0?String(m.id):'solid'}
export function retainDecalReceivers(system,chunk,masks){
 for(const material of masks){
  if(!(material.alphaTest>0))continue;
  system.materialResources.retainValue(material,chunk.materialKeys);
  // Null slots do not refer to textures that are still loading.
  if(material.map)system.textureResources.retainValue(material.map,chunk.textureKeys);
  if(material.alphaMap&&material.alphaMap!==material.map)
   system.textureResources.retainValue(material.alphaMap,chunk.textureKeys);
 }
}

export async function projectDecalGeometry(T,items,definitions,receivers,heightScale=1,cancelled=()=>false,scheduling={}){
 const workMs=scheduling.workMs??6,yieldTask=scheduling.yieldTask??pause;
 const poly=polygon(T),scratch=polygon(T),world=new T.Vector3();
 const candidates=[],buckets=new Map();let deadline=performance.now()+workMs,visited=0;
 for(const item of [...items].sort((a,b)=>a.stableId.localeCompare(b.stableId))){
  const d=definitions.get(item.definitionId),projector=decalProjector(T,item,heightScale);if(!d)continue;
  const region=d.atlasRegion,u0=region[0]/d.atlasColumns,u1=(region[1]+1)/d.atlasColumns,v0=1-(region[3]+1)/d.atlasRows,v1=1-region[2]/d.atlasRows;
  const raw=String(item.color||''),color=new T.Color(/^#[0-9a-f]{6}([0-9a-f]{2})?$/i.test(raw)?raw.slice(0,7):'#ffffff'),alpha=/^#[0-9a-f]{8}$/i.test(raw)?parseInt(raw.slice(7,9),16)/255:1;
  for(const receiver of receivers){
   if(cancelled())return null;if(!receiver.bounds.intersectsBox(projector.bounds))continue;
   const g=receiver.geometry,p=g.getAttribute('position'),uv=g.getAttribute(receiver.material.map?.channel===1?'uv1':'uv'),maskUv=g.getAttribute(receiver.material.alphaMap?.channel===1?'uv1':'uv'),coverage=g.getAttribute('scraplabCloseCovered'),ix=g.index,transform=new T.Matrix4().multiplyMatrices(projector.inverse,receiver.matrix),localBounds=projector.bounds.clone().applyMatrix4(receiver.inverse);
   const hits=triangleIndex(T,g).query(localBounds,candidates),key=maskKey(receiver.material);
   if(!buckets.has(key))buckets.set(key,{material:receiver.material,runs:[],positions:[],uvs:[],coverageUvs:[],maskUvs:[],colors:[],owners:[]});const bucket=buckets.get(key);
   const reverse=hits.length>0&&receiver.matrix.determinant()<0;
   const firstCorner=bucket.positions.length/3;
   for(let k=0;k<hits.length;k++){
    const offset=hits[k];
    if(++visited%256===0&&performance.now()>deadline){await yieldTask();deadline=performance.now()+workMs;if(cancelled())return null}
    const i0=ix?ix.getX(offset):offset,i1=ix?ix.getX(offset+1):offset+1,i2=ix?ix.getX(offset+2):offset+2;
    if(coverage&&coverage.getX(i0)>.5&&coverage.getX(i1)>.5&&coverage.getX(i2)>.5)continue;
    const m0=readCorner(poly[0],i0,p,uv,maskUv,transform);
    const m1=readCorner(poly[1],i1,p,uv,maskUv,transform);
    const m2=readCorner(poly[2],i2,p,uv,maskUv,transform);
    if(m0&m1&m2)continue;
    let n=3,vertices=poly,other=scratch;
    if(m0|m1|m2){
     for(let axis=0;axis<3&&n>=3;axis++)for(let sign=-1;sign<=1;sign+=2){
      n=clip(vertices,other,n,clipAxes[axis],sign);
      const swap=vertices;vertices=other;other=swap;
      if(n<3)break;
     }
    }
    for(let j=1;j+1<n;j++){
     // Edge-on faces have no projected area. Preserve triangle and owner order.
     const a=vertices[0].p,b=vertices[j].p,c=vertices[j+1].p;
     if(Math.abs((b.x-a.x)*(c.z-a.z)-(b.z-a.z)*(c.x-a.x))<1e-12)continue;
     for(let v=0;v<3;v++){
      const vertex=vertices[v===0?0:reverse?j+2-v:j+v-1];world.copy(vertex.p).applyMatrix4(projector.matrix);
      bucket.positions.push(world.x,world.y,world.z);
      bucket.uvs.push(u0+(vertex.p.x+.5)*(u1-u0),v0+(.5-vertex.p.z)*(v1-v0));
      bucket.coverageUvs.push(vertex.uv.x,vertex.uv.y);bucket.maskUvs.push(vertex.maskUv.x,vertex.maskUv.y);
      bucket.colors.push(color.r,color.g,color.b,alpha)
     }
     bucket.owners.push(item);
    }
   }
   // High quality omits back walls and ceilings. Keep decal winding and
   // side in sync with their receiver. Record only nonempty contiguous
   // runs so mixed receivers retain the same blend order and pick ids.
   const added=bucket.positions.length/3-firstCorner;
   if(added){
    const last=bucket.runs[bucket.runs.length-1];
    if(last&&last.material.side===receiver.material.side)last.count+=added;
    else bucket.runs.push({start:firstCorner,count:added,material:receiver.material});
   }
   if(performance.now()>deadline){await yieldTask();deadline=performance.now()+workMs}
  }
 }
 if(cancelled())return null;
 return buildProjection(T,buckets);
}

// Preserve the index sequence in projector/face order. A receiver group may
// share corners only when all 13 Float32 components are bit-identical. A small
// direct-mapped table is sufficient for adjacent triangles. Hash collisions
// only cost an extra vertex. No welding across a material boundary, no epsilon.
function buildProjection(T,buckets){
 let count=0,firstSide,mixed=false;
 for(const b of buckets.values()){
  count+=b.positions.length/3;
  for(const {material:m} of b.runs){
   const side=m.side??T.DoubleSide;
   if(firstSide===undefined)firstSide=side;
   else if(side!==firstSide)mixed=true;
  }
 }
 // The draw shader needs one byte only on mixed-sided projections.
 // Keep actual face ranges too, for Three's picker and the grouped fallback.
 const sides=mixed?new Uint8Array(count):null;
 const geometry=new T.BufferGeometry(),masks=[],owners=new Array(count/3);
 const pos=new Float32Array(count*3),uv=new Float32Array(count*2),
  recv=new Float32Array(count*2),mask=new Float32Array(count*2),color=new Float32Array(count*4);
 const p=new Uint32Array(pos.buffer),u=new Uint32Array(uv.buffer),a=new Uint32Array(recv.buffer),
  m=new Uint32Array(mask.buffer),c=new Uint32Array(color.buffer);
 const indices=count<65535?new Uint16Array(count):new Uint32Array(count);
 const lookup=count>=512?new Uint32Array(Math.min(65536,2**Math.ceil(Math.log2(count)))):null;
 let vertices=0,offset=0;
 for(const b of buckets.values()){
  const length=b.positions.length/3;if(!length)continue;
  for(const run of b.runs){
   geometry.addGroup(offset+run.start,run.count,masks.length);masks.push(run.material);
   if(sides)sides.fill(run.material.side??T.DoubleSide,vertices+run.start,vertices+run.start+run.count);
  }
  for(let j=0;j<b.owners.length;j++)owners[offset/3+j]=b.owners[j];
  const first=vertices;
  // Write into the unused tail. Compact in-place towards the front, so even
  // large road groups require no second set of growable JS component arrays.
  pos.set(b.positions,first*3);uv.set(b.uvs,first*2);recv.set(b.coverageUvs,first*2);
  mask.set(b.maskUvs,first*2);color.set(b.colors,first*4);
  if(!lookup||length<48){
   for(let j=0;j<length;j++)indices[offset++]=vertices++;
   continue;
  }
  const mod=lookup.length-1;
  for(let i=first;i<first+length;i++){
   const px=i*3,tx=i*2,cx=i*4;
   let h=Math.imul(p[px],0x9e3779b1)^Math.imul(p[px+1],0x85ebca77)^Math.imul(p[px+2],0xc2b2ae3d);
   h=(h^(h>>>16))&mod;
   const j=lookup[h]-1,py=j*3,ty=j*2,cy=j*4;
   if(j>=first&&(!sides||sides[j]===sides[i])&&p[px]===p[py]&&p[px+1]===p[py+1]&&p[px+2]===p[py+2]&&
      u[tx]===u[ty]&&u[tx+1]===u[ty+1]&&a[tx]===a[ty]&&a[tx+1]===a[ty+1]&&
      m[tx]===m[ty]&&m[tx+1]===m[ty+1]&&c[cx]===c[cy]&&c[cx+1]===c[cy+1]&&
      c[cx+2]===c[cy+2]&&c[cx+3]===c[cy+3]){indices[offset++]=j;continue}
   if(vertices!==i){
    if(sides)sides[vertices]=sides[i];
    const q=vertices*3,t=vertices*2,k=vertices*4;
    p[q]=p[px];p[q+1]=p[px+1];p[q+2]=p[px+2];
    u[t]=u[tx];u[t+1]=u[tx+1];a[t]=a[tx];a[t+1]=a[tx+1];m[t]=m[tx];m[t+1]=m[tx+1];
    c[k]=c[cx];c[k+1]=c[cx+1];c[k+2]=c[cx+2];c[k+3]=c[cx+3];
   }
   lookup[h]=vertices+1;indices[offset++]=vertices++;
  }
 }
 const set=(name,data,size)=>geometry.setAttribute(name,new T.BufferAttribute(vertices===count?data:data.slice(0,vertices*size),size));
 if(sides)set('receiverSide',sides,1);
 set('position',pos,3);set('uv',uv,2);set('receiverUv',recv,2);set('color',color,4);set('receiverMaskUv',mask,2);
 geometry.setIndex(new T.BufferAttribute(vertices<65535&&indices.BYTES_PER_ELEMENT===4?new Uint16Array(indices):indices,1));
 geometry.computeBoundingBox();geometry.computeBoundingSphere();
 indexProjectedFaces(geometry);
 geometry.userData.assetFacePlacements=owners;geometry.userData.projectedTriangles=owners.length;
 return {geometry,masks};
}


// In the overhead scene the (1.5,2.5) transparent sort interval is reserved
// for projected decals. Masked and large receivers still act as sort barriers.
// Combine only consecutive, identical, unmasked draws in the exact r185 order.
// Reuse the first mesh's sort sphere/id and restore all sources before picking.
const plainProjections=new WeakSet(),pageLimit=12*1024*1024;
const decalSort=(a,b)=>a.mesh.renderOrder-b.mesh.renderOrder||(b.z<a.z?-1:b.z>a.z?1:0)||a.mesh.id-b.mesh.id;
export function disposeProjectedPages(system){
 const pages=system.decalPages;
 if(!pages)return;
 for(const slot of pages.slots.values())slot.g.dispose();
 pages.slots.clear();system.decalPages=null;
}
function decalSlot(T,pages,list,first,end,vertices,indices,withSides){
 const mesh=list[first].mesh,id=mesh.id;
 let slot=pages.slots.get(id);
 if(slot){
  pages.slots.delete(id);
  if(slot.pos.count<vertices||slot.ix.count<indices||!!slot.side!==withSides){
   pages.bytes-=slot.bytes;slot.g.dispose();slot=null;
  }
 }
 if(!slot){
  const v=Math.min(65534,Math.ceil(vertices*1.25)),n=Math.ceil(indices*1.25),bytes=v*(withSides?37:36)+n*2;
  while(pages.bytes+bytes>pageLimit||pages.slots.size>=128){
   const key=pages.slots.keys().next().value,old=pages.slots.get(key);
   if(!old||old.frame===pages.frame)return;
   pages.slots.delete(key);pages.bytes-=old.bytes;old.g.dispose();
  }
  const attribute=(size,width,A=Float32Array)=>new T.BufferAttribute(new A(size*width),width).setUsage(T.DynamicDrawUsage);
  const g=new T.BufferGeometry(),pos=attribute(v,3),uv=attribute(v,2),color=attribute(v,4),ix=attribute(n,1,Uint16Array);
  g.setAttribute('position',pos);g.setAttribute('uv',uv);g.setAttribute('color',color);
  g.setIndex(ix);g.boundingSphere=new T.Sphere();
  const side=withSides?attribute(v,1,Uint8Array):null;
  if(side)g.setAttribute('receiverSide',side);
  slot={g,pos,uv,color,side,ix,keys:[],bytes};pages.bytes+=bytes;
 }
 pages.slots.set(id,slot);slot.frame=pages.frame;
 const {g,pos,uv,color,side,ix,keys}=slot;
 let dirty=keys.length!==end-first;
 for(let i=first;!dirty&&i<end;i++)dirty=keys[i-first]!==list[i].mesh.geometry.id;
 if(dirty){
  let v=0,j=0;keys.length=end-first;
  for(let i=first;i<end;i++){
   const source=list[i].mesh.geometry,a=source.attributes;
   keys[i-first]=source.id;
   pos.array.set(a.position.array,v*3);uv.array.set(a.uv.array,v*2);color.array.set(a.color.array,v*4);
   if(side){
    if(list[i].mixed)side.array.set(a.receiverSide.array,v);
    else side.array.fill(list[i].material.side,v,v+a.position.count);
   }
   const index=source.index.array;
   for(let k=0;k<index.length;k++)ix.array[j++]=v+index[k];
   v+=a.position.count;
  }
  for(const attr of [pos,uv,color,ix,side]){
   if(!attr)continue;
   attr.clearUpdateRanges();attr.addUpdateRange(0,attr===ix?j:v*attr.itemSize);attr.needsUpdate=true;
  }
  g.setDrawRange(0,j);g.boundingSphere.copy(mesh.geometry.boundingSphere);
 }
 return g;
}
function collectPage(pages,p,mesh,T) {
 const g=mesh.geometry,s=g.boundingSphere;
 if(!s||!mesh.frustumCulled||mesh.renderOrder<=1.5||mesh.renderOrder>=2.5||
    mesh.layers.mask!==1||mesh.parent?.renderOrder!==0||!mesh.matrixWorld.equals(pages.identity)){
  pages.blocked=true;return;
 }
 if(!p.frustum.intersectsSphere(s)){
  // Fixed leaf meshes use the same camera and world sphere as Three.
  // Avoid preparing streams for offscreen meshes during an overhead pass.
  if(mesh.userData.assetExact&&!mesh.matrixAutoUpdate&&!mesh.matrixWorldNeedsUpdate&&
     !mesh.children.length&&mesh.matrix.equals(pages.identity)&&
     mesh.parent&&!mesh.parent.matrixWorldNeedsUpdate&&!mesh.parent.matrixAutoUpdate){
   pages.outside.push(mesh);mesh.visible=false;
   return false;
  }
  return;
 }
 const material=mesh.material[0],a=g.attributes,group=g.groups[0];
 // Mixed pages can donate their already prepared face shader. A masked
 // page, an unverified buffer or a nonstandard material is still a barrier.
 const entry=mesh.material.length>1&&a.position.count<=2048&&decalDraws.get(mesh.material);
 const mixed=entry?.plainMixed&&entry.geometry===g&&g.index===entry.index&&!a.receiverSide?.version&&
    a.receiverSide?.count===a.position.count&&entry.material;
 const plain=mesh.material.length===1&&g.groups.length===1&&group.start===0&&group.count===g.index?.count&&group.materialIndex===0;
 const eligible=(plain||mixed)&&plainProjections.has(material)&&material.visible&&material.map&&
  material.transparent&&!material.depthWrite&&material.onBeforeCompile===T.Material.prototype.onBeforeCompile&&
  g.index?.count>0&&a.position.count<=2048&&g.drawRange.start===0&&g.drawRange.count>=g.index.count&&
  !a.position.version&&!a.uv.version&&!a.color.version&&!g.index.version;
 const slot=pages.list[pages.count]??={};
 pages.count++;slot.mesh=mesh;slot.material=eligible?material:null;slot.mixed=eligible&&mixed;
 slot.z=pages.point.copy(s.center).applyMatrix4(p.projection).z;
}
function combinePages(pages,T,saved){
 const list=pages.list;
 list.length=pages.count;list.sort(decalSort);
 for(let i=0;i<list.length;){
  const first=i++,{mesh,material}=list[first];
  if(!material)continue;
  let v=mesh.geometry.attributes.position.count,n=mesh.geometry.index.count,mixed=list[first].mixed;
  while(i<list.length){
   const next=list[i],g=next.mesh.geometry;
   if(!next.material||next.material.map!==material.map||(!mixed&&!next.mixed&&next.material.side!==material.side)||next.material.opacity!==material.opacity||
      next.mesh.renderOrder!==mesh.renderOrder||v+g.attributes.position.count>32768||n+g.index.count>196608)break;
   mixed||=next.mixed;i++;v+=g.attributes.position.count;n+=g.index.count;
  }
  if(i===first+1)continue;
  const g=decalSlot(T,pages,list,first,i,v,n,!!mixed);
  if(!g)continue;
  pages.changes.push(mesh,mesh.geometry);
  saved.push(mesh,mesh.material);
  mesh.geometry=g;mesh.material=mixed||material;
  for(let j=first+1;j<i;j++){
   const sibling=list[j].mesh;
   pages.hidden.push(sibling);sibling.visible=false;
  }
 }
 pages.savedDraws=pages.hidden.length;
}

const decalDraws=new WeakMap();
export function projectedDecalMaterials(T,texture,masks,geometry=null){
 const materials=(masks.length?masks:[null]).map(receiver=>{
  const material=new T.MeshBasicMaterial({color:0xffffff,map:texture,vertexColors:true,transparent:true,alphaTest:0,depthTest:true,depthWrite:false,side:receiver?.side??T.DoubleSide,forceSinglePass:true,polygonOffset:true,polygonOffsetFactor:-2,polygonOffsetUnits:-2});
  material.scraplabStaticUV=true;
  if(!receiver?.alphaTest)plainProjections.add(material);
  if(receiver?.alphaTest>0){
   const diffuse=receiver.map,mask=receiver.alphaMap;diffuse?.updateMatrix();mask?.updateMatrix();
   material.onBeforeCompile=shader=>{
    Object.assign(shader.uniforms,{receiverDiffuse:{value:diffuse||texture},receiverMask:{value:mask||texture},receiverDiffuseMatrix:{value:diffuse?.matrix||new T.Matrix3()},receiverMaskMatrix:{value:mask?.matrix||new T.Matrix3()},receiverHasDiffuse:{value:diffuse&&!receiver.userData?.scraplabPainted?1:0},receiverHasMask:{value:mask?(receiver.userData?.scraplabAsgMask?2:1):0},receiverThreshold:{value:receiver.alphaTest},receiverOpacity:{value:receiver.opacity}});
    shader.vertexShader=shader.vertexShader.replace('#include <common>','#include <common>\nattribute vec2 receiverUv, receiverMaskUv; varying vec2 vReceiverUv, vReceiverMaskUv;').replace('#include <begin_vertex>','#include <begin_vertex>\nvReceiverUv=receiverUv; vReceiverMaskUv=receiverMaskUv;');
    shader.fragmentShader=shader.fragmentShader.replace('#include <common>','#include <common>\nvarying vec2 vReceiverUv, vReceiverMaskUv; uniform sampler2D receiverDiffuse,receiverMask; uniform mat3 receiverDiffuseMatrix,receiverMaskMatrix; uniform float receiverHasDiffuse,receiverHasMask,receiverThreshold,receiverOpacity;').replace('#include <clipping_planes_fragment>','#include <clipping_planes_fragment>\nfloat receiverAlpha=receiverOpacity; if(receiverHasDiffuse>.5)receiverAlpha*=texture2D(receiverDiffuse,(receiverDiffuseMatrix*vec3(vReceiverUv,1.0)).xy).a; if(receiverHasMask>.5){vec4 value=texture2D(receiverMask,(receiverMaskMatrix*vec3(vReceiverMaskUv,1.0)).xy); receiverAlpha*=receiverHasMask>1.5?value.r:value.g;} if(receiverAlpha<receiverThreshold)discard;');
   };material.customProgramCacheKey=()=> 'scraplab-projected-decal-cutout-v2';
  }
  return material;
 });
 if(geometry&&materials.length>1){
  // Validate only the disjoint masked tail when the render view can draw
  // terrain separately. Avoid walking the (often million-index) plain range.
  const front=plainProjections.has(materials[0])&&projectedDrawGeometry(geometry,true);
  const tail=front?.groups?.[1]?.scraplabReceiverRange?.geometry;
  if(tail)tail.groups=front.groups.slice(1).map(({start,count,materialIndex})=>({start,count,materialIndex}));
  const pages=[],material=projectedDrawMaterial(T,tail||geometry,masks,materials,pages);
  if(material){
   const index=geometry.index;
   if(!pages.length)pages.push({start:0,count:(tail||geometry).index.count,material});
   const prepared=pages.map(p=>p.material);
   const ranges=pages.map(({start,count},i)=>({start,count,materialIndex:i}));
   const split=tail?{
    front,tail,materials:[materials[0],...prepared],
    groups:[front.groups[0],...ranges.map((g,i)=>({...g,materialIndex:i+1,scraplabReceiverRange:front.groups[1].scraplabReceiverRange}))]
   }:null;
   const side=geometry.attributes.receiverSide;
   const plainMixed=!!side&&!split&&materials.every(m=>plainProjections.has(m));
   decalDraws.set(materials,{geometry,index,version:index.version,material,split,plainMixed,side,prepared,ranges});
   const retire=()=>{
    materials[0].removeEventListener('dispose',retire);
    decalDraws.delete(materials);for(const m of prepared)m.dispose();
   };
   materials[0].addEventListener('dispose',retire);
  }
 }
 return materials;
}

// Three compiles an array of materials separately. Use the actual active
// variant (including the range shader) with the staged geometry, without
// changing a live mesh while another render or an async load is in progress.
export function warmProjectedDecals(system,staged){
 const batcher=system.renderBatcher;
 if(!batcher?.warmup||!staged.length)return;
 const inputs=[];
 for(const item of staged){
  const list=item.materials||item.material,geometry=item.geometry;
  const draw=decalDraws.get(list);
  if(draw?.split&&batcher.warmContext?.renderer?.scraplabReceiverRanges){
   inputs.push({material:list[0],geometry:draw.split.front});
   for(const material of draw.prepared)inputs.push({material,geometry:draw.split.tail});
  }else if(draw&&!draw.split){for(const material of draw.prepared)inputs.push({material,geometry})}
  else for(const material of list)inputs.push({material,geometry});
 }
 return batcher.warmup(inputs);
}

// The same object, geometry, depth sort key and vertex sequence are presented
// to Three. Restore the full source array for raycasting and projection even if
// a render pass throws or the WebGL context goes away mid-frame.
export function renderProjectedDecals(system,draw,camera=null){
 const saved=system.decalDrawStack??=[],streams=system.decalStreamStack??=[],groups=system.decalGroupStack??=[];
 if(saved.length||system.drawingDecals)return draw();
 const T=system.THREE,b=system.renderBatcher,p=camera?.isOrthographicCamera&&b?.active&&b.prepared;
 const pages=p&&T.REVISION==='185'&&(system.decalPages??={
   slots:new Map(),frame:0,bytes:0,list:[],point:new T.Vector3(),identity:new T.Matrix4(),changes:[],hidden:[],outside:[]
 });
 if(pages){pages.frame++;pages.count=0;pages.blocked=false}
 system.drawingDecals=true;
 try{
  for(const chunk of system.chunks.values())if(chunk.group.visible&&!chunk.disposed){
   for(const mesh of chunk.surfaceMeshes){
    if(!mesh.visible||!mesh.userData.assetDecal)continue;
    if(pages&&!pages.blocked&&collectPage(pages,p,mesh,T)===false)continue;
    const materials=mesh.material,source=mesh.geometry;
    if(source.attributes.position?.count>=4096&&T.REVISION==='185'){
     const split=b?.warmContext?.renderer?.scraplabReceiverRanges&&Array.isArray(materials)&&plainProjections.has(materials[0]);
     const view=projectedDrawGeometry(source,split);
     if(view){
      streams.push(mesh,source);mesh.geometry=view;
     }
    }
    if(materials.length<2)continue;
    const entry=decalDraws.get(materials);
    if(!entry||entry.geometry!==source||entry.index!==source.index||
       entry.version!==entry.index.version||entry.side!==source.attributes.receiverSide||entry.side?.version)continue;
    if(entry.split&&mesh.geometry!==entry.split.front)continue;
    if(entry.prepared.length===1)entry.material.opacity=materials[0].opacity;
    else for(const m of entry.prepared)m.opacity=materials[0].opacity;
    if(entry.split||entry.prepared.length>1){
     groups.push(mesh.geometry,mesh.geometry.groups);
     mesh.geometry.groups=entry.split?.groups||entry.ranges;
    }
    saved.push(mesh,materials);
    mesh.material=entry.split?.materials||(entry.prepared.length>1?entry.prepared:entry.material);
   }
  }
  if(pages&&!pages.blocked)combinePages(pages,T,saved);
  return draw();
 }finally{
  system.drawingDecals=false;
  if(pages){
   for(let i=0;i<pages.changes.length;i+=2)pages.changes[i].geometry=pages.changes[i+1];
   for(const mesh of pages.hidden)mesh.visible=true;
   for(const mesh of pages.outside)mesh.visible=true;
   pages.outside.length=0;
   for(const item of pages.list){item.mesh=null;item.material=null;item.mixed=null}
   pages.changes.length=pages.hidden.length=0;
  }
  // A combined page can temporarily replace a combined receiver draw.
  for(let i=saved.length-2;i>=0;i-=2)saved[i].material=saved[i+1];
  for(let i=groups.length-2;i>=0;i-=2)groups[i].groups=groups[i+1];
  groups.length=0;
  for(let i=0;i<streams.length;i+=2)streams[i].geometry=streams[i+1];
  streams.length=saved.length=0;
 }
}

// Poll cheap receiver inputs, not transformed instance bounds and long spatial
// signatures. Retain the exact index until a receiving surface actually changes.
function receiverSignature(r){return `${r.key}:${r.geometry.id}:${r.geometry.getAttribute('position').version}:${r.geometry.index?.version||0}:${r.geometry.drawRange.start}:${r.geometry.drawRange.count}:${r.geometry.getAttribute('scraplabCloseCovered')?.version||0}:${r.material.id}:${r.material.side}:${r.matrix.elements.join(',')}`}
// The raster swaps its overview and detail textures at the camera boundary.
// Projection reads only the alpha-test mask and the two UV channel choices.
// An opaque swap with the same channels leaves every clipped vertex intact.
function rasterProjectionMaterial(m){
 return !m||m.alphaTest>0?null:(m.map?.channel===1?1:0)|(m.alphaMap?.channel===1?2:0);
}
function receiverStateChanged(r,mesh,chunk,rasterReuse=false){
 const g=mesh.geometry,p=g.attributes.position,c=g.attributes.scraplabCloseCovered;
 return !r.world||r.chunk!==chunk||r.geometry!==g||r.position!==p||r.positionCount!==p.count||r.positionVersion!==p.version||r.index!==g.index||r.indexVersion!==g.index?.version||r.start!==g.drawRange.start||r.count!==g.drawRange.count||r.coverage!==c||(!rasterReuse&&r.coverageVersion!==c?.version)||
  r.side!==mesh.material.side||(r.material!==mesh.material&&!(rasterReuse&&r.rasterMaterial!=null&&r.rasterMaterial===rasterProjectionMaterial(mesh.material)))||r.instances!==(mesh.isInstancedMesh?mesh.count:1)||r.instanceMatrix!==mesh.instanceMatrix||r.instanceVersion!==mesh.instanceMatrix?.version||!r.world.equals(mesh.matrixWorld);
}
function captureReceiverState(r,mesh,chunk){
 const g=mesh.geometry,p=g.attributes.position,c=g.attributes.scraplabCloseCovered;
 Object.assign(r,{chunk,geometry:g,position:p,positionCount:p.count,positionVersion:p.version,index:g.index,indexVersion:g.index?.version,start:g.drawRange.start,count:g.drawRange.count,coverage:c,coverageVersion:c?.version,material:mesh.material,side:mesh.material.side,instances:mesh.isInstancedMesh?mesh.count:1,instanceMatrix:mesh.instanceMatrix,instanceVersion:mesh.instanceMatrix?.version});
 if(r.world)r.world.copy(mesh.matrixWorld);else r.world=mesh.matrixWorld.clone();
}
// A managed model's matrix and GPU buffers stay fixed until the owner revises
// the chunk. Share its diagnostic prefix across instances. Ordinary projection
// compares numeric tokens, so only diagnostics need to format a whole matrix.
// For an affine matrix each coordinate takes its extrema at the two
// corners selected by the signs of that row. Keep Three's summation order
// (including translations) so a point on a grid boundary stays in its bin.
function receiverBounds(source,matrix){
 const box=source.clone(),e=matrix.elements,l=source.min,h=source.max;
 if(e[3]!==0||e[7]!==0||e[11]!==0||e[15]!==1||source.isEmpty()||
    !Number.isFinite(l.x+l.y+l.z+h.x+h.y+h.z))return box.applyMatrix4(matrix);
 const x0=e[0]*l.x,x1=e[0]*h.x,y0=e[4]*l.y,y1=e[4]*h.y,z0=e[8]*l.z,z1=e[8]*h.z;
 const u0=e[1]*l.x,u1=e[1]*h.x,v0=e[5]*l.y,v1=e[5]*h.y,w0=e[9]*l.z,w1=e[9]*h.z;
 const s0=e[2]*l.x,s1=e[2]*h.x,t0=e[6]*l.y,t1=e[6]*h.y,r0=e[10]*l.z,r1=e[10]*h.z;
 box.min.set(Math.min(x0,x1)+Math.min(y0,y1)+Math.min(z0,z1)+e[12],
  Math.min(u0,u1)+Math.min(v0,v1)+Math.min(w0,w1)+e[13],
  Math.min(s0,s1)+Math.min(t0,t1)+Math.min(r0,r1)+e[14]);
 box.max.set(Math.max(x0,x1)+Math.max(y0,y1)+Math.max(z0,z1)+e[12],
  Math.max(u0,u1)+Math.max(v0,v1)+Math.max(w0,w1)+e[13],
  Math.max(s0,s1)+Math.max(t0,t1)+Math.max(r0,r1)+e[14]);
 return box;
}

class MeshReceiver{
 constructor(mesh,chunk,matrix,geometry,instance,stamp,packed=null){
  this.mesh=mesh;this.chunk=chunk;this.geometry=geometry;this.material=mesh.material;
  this._matrix=packed?null:matrix;this.packed=packed;
  this.bounds=receiverBounds(geometry.boundingBox,matrix);
  this.instance=instance;this._key=null;this._inverse=null;this.stamp=stamp;this.gate=null;this.slot=-1;this.membership=undefined;this.projectionToken=undefined;
 }
 // The matrix belongs to this snapshot. Unqueried surfaces need neither
 // an inverse nor a string sort key, even if the source later moves.
 get matrix(){
  if(!this._matrix){
   this._matrix=new this.packed.Matrix().fromArray(this.packed.values,this.instance*16);
   this.packed=null;
  }
  return this._matrix;
 }
 get key(){return this._key??=this.mesh.id+':'+this.instance}
 get inverse(){return this._inverse??=this.matrix.clone().invert()}
 get signature(){return this.key+':'+this.stamp+':'+this.matrix.elements.join(',')}
}
function meshReceivers(T,mesh,chunk){
 const result=[],g=mesh.geometry;if(!g.boundingBox)g.computeBoundingBox();
 const stamp=[g.id,g.attributes.position.version,g.index?.version||0,g.drawRange.start,g.drawRange.count,
  g.attributes.scraplabCloseCovered?.version||0,mesh.material.id,mesh.material.side].join(':');
 const instance=new T.Matrix4(),count=mesh.isInstancedMesh?mesh.count:1;
 // Most instanced surfaces are indexed for culling and never projected.
 // With a stock instance buffer and identity parent, the Float32 elements
 // already are world matrices. Take an independent snapshot in one allocation
 // before any async projection or subsequent live buffer edits.
 const attribute=mesh.instanceMatrix;
 if(count>=3&&Number.isInteger(count)&&mesh.matrixWorld.equals(instance)&&
    mesh.getMatrixAt===T.InstancedMesh?.prototype.getMatrixAt&&
    attribute?.isInstancedBufferAttribute&&attribute.itemSize===16&&
    attribute.array?.constructor===Float32Array&&count*16<=attribute.array.length){
  const packed={Matrix:T.Matrix4,values:new Float32Array(count*16)};
  for(let i=0;i<count;i++){
   // Preserve the precise signed zeros of Three's identity multiply.
   instance.fromArray(attribute.array,i*16).premultiply(mesh.matrixWorld);
   packed.values.set(instance.elements,i*16);
   if(Math.abs(instance.determinant())<1e-12)continue;
   result.push(new MeshReceiver(mesh,chunk,instance,g,i,stamp,packed));
  }
  return result;
 }
 for(let i=0;i<count;i++){
  const matrix=mesh.matrixWorld.clone();if(mesh.isInstancedMesh){mesh.getMatrixAt(i,instance);matrix.multiply(instance)}if(Math.abs(matrix.determinant())<1e-12)continue;
  result.push(new MeshReceiver(mesh,chunk,matrix,g,i,stamp));
 }
 return result;
}
// The raster mesh is one projection receiver, but a close cell replaces only
// its own disjoint triangles. Preserve the mesh, ordering and worker inputs.
// Reuse its identity only for verified, owner-written coverage-only changes.
function localCoverage(mesh){
 const g=mesh.geometry,a=g.attributes.scraplabCloseCovered,c=a?.scraplabCells;
 if(!c||!mesh.userData.terrain||mesh.isInstancedMesh||a.version!==c.version||
    g.attributes.position!==c.position||c.position.version!==0||g.index!==c.index||c.index?.version!==0)return null;
 const e=mesh.matrixWorld.elements;
 for(let i=0;i<16;i++)if(e[i]!== (i%5===0?1:0))return null;
 return c;
}

// An oblique wall decal can span thousands of model instances far above
// ground. A terrain detail switch underneath it should invalidate the draw
// only if at least one terrain triangle could reach the projection volume.
// Use the exact rejection planes and tolerance of readCorner. A single
// uncertain triangle keeps the full projection and its original inputs.
function canReachProjection(test,receiver,range){
 const g=receiver.geometry,pos=g.attributes.position,index=g.index;
 if(!pos||!index||pos.version||index.version||pos.isInterleavedBufferAttribute||
    pos.normalized||pos.itemSize!==3||!(pos.array instanceof Float32Array))return true;
 const key=range||receiver,cached=test.cells.get(key);
 if(cached!==undefined)return cached;
 const start=range?.start??0,n=range?.count??pos.count;
 const begin=range?range.indexStart:0,end=range?begin+range.indexCount:index.count;
 if(!(n>0&&n<=1089&&begin>=0&&end>begin&&end<=index.count&&start+n<=pos.count))return true;
 const x=pos.array,ix=index.array,flags=test.flags??=new Uint8Array(1089),e=test.inverse.elements;
 let outside=63;
 for(let i=0,t=start*3;i<n;i++,t+=3){
  const a=x[t],b=x[t+1],c=x[t+2];
  const u=e[0]*a+e[4]*b+e[8]*c+e[12],v=e[1]*a+e[5]*b+e[9]*c+e[13],w=e[2]*a+e[6]*b+e[10]*c+e[14];
  const bits=(u<-.5000001?1:u>.5000001?2:0)|
             (v<-.5000001?4:v>.5000001?8:0)|(w<-.5000001?16:w>.5000001?32:0);
  if(!bits){test.cells.set(key,true);return true}
  flags[i]=bits;outside&=bits;
 }
 if(!outside)for(let i=begin;i<end;i+=3){
  const a=ix[i]-start,b=ix[i+1]-start,c=ix[i+2]-start;
  if(a<0||a>=n||b<0||b>=n||c<0||c>=n||!(flags[a]&flags[b]&flags[c])){
   test.cells.set(key,true);return true;
  }
 }
 test.cells.set(key,false);return false;
}

function projectionStamp(nearby,bounds,heightScale,test){
 if(!test)return heightScale+'|'+nearby.map(r=>projectionInput(r,bounds)).join(',');
 const parts=[];
 let solid=false;
 for(const receiver of nearby){
  if(!(receiver.material.alphaTest>0)){
   // Empty solid buckets still establish mask order before clipping.
   // Retain their position relative to every alpha-tested receiver.
   if(!solid){parts.push('solid');solid=true}
   if(receiver.mesh.userData.closeTerrain&&receiver.mesh.userData.terrain&&
      receiver.matrix.equals(test.identity)&&!canReachProjection(test,receiver))continue;
  }
  parts.push(projectionInput(receiver,bounds,test));
 }
 return heightScale+'|'+parts.join(',');
}

function overlapsCell(bounds,range){
 // Include both cells at a shared edge and the clipping tolerance.
 for(const box of bounds)if(box.min.x<=range.x+64.001&&box.max.x>=range.x-.001&&
   box.min.z<=range.z+64.001&&box.max.z>=range.z-.001)return true;
 return false;
}
function projectionInput(receiver,bounds,test=null){
 const coverage=receiver.localCoverage;
 if(!coverage)return receiver.projectionToken;
 let key=receiver.projectionToken+':';
 for(const range of coverage.covered)
  if(overlapsCell(bounds,range)&&(!test||canReachProjection(test,receiver,range)))key+=range.start+'.';
 return key;
}

// An earlier query can survive several yields while terrain switches to
// close meshes. Its signature refers to that query's cell flags, whereas
// the worker serializes the live buffer at dispatch. Check both ends of
// the queue (also used by cooperative projection) so geometry computed
// with changed flags cannot be published under the old signature.
function guardCoverage(T,items,receivers,heightScale,cancelled){
 let checks,bounds;
 for(const receiver of receivers)if(receiver.localCoverage){
  (checks??=[]).push({receiver,version:receiver.localCoverage.version});
 }
 if(!checks)return cancelled;
 return ()=>{
  if(cancelled?.())return true;
  for(const check of checks){
   const r=check.receiver,a=r.geometry.attributes.scraplabCloseCovered,c=r.localCoverage;
   if(a!==c.attribute)return true;
   if(check.version===a.version)continue;
   if(localCoverage(r.mesh)!==c.source)return true;
   // Ignore unrelated writes to other cells in this tile. Covered is a
   // filtered subsequence of ranges, in the same order.
   let next=0;
   for(const range of c.source.ranges){
    const was=c.covered[next]===range;
    if(was)next++;
    if(was===(a.array[range.start]>.5))continue;
    bounds??=items.map(item=>decalProjector(T,item,heightScale).bounds);
    if(overlapsCell(bounds,range))return true;
   }
   check.version=a.version;
  }
  return false;
 };
}

function receiverBinKey(x,z){
 // Exact signed 26-bit coordinate pairs. Preserve arbitrary large keys.
 return x>=-33554432&&x<33554432&&z>=-33554432&&z<33554432?x*67108864+z:x+','+z;
}
// Receivers are private to this index. Keep the full-scan list packed and
// use each receiver's slot for constant-time removal. Map resizing during
// eviction otherwise rehashes tens of thousands of unaffected receivers.
// Full queries sort by the stable source key before returning candidates.
class ReceiverMemberships{
 constructor(){this.items=[]}
 get size(){return this.items.length}
 keys(){return this.items.values()}
 *values(){for(const r of this.items)yield r.membership}
 get(r){return this.items[r.slot]===r?r.membership:undefined}
 set(r,membership){
  r.membership=membership;
  if(this.items[r.slot]!==r){r.slot=this.items.length;this.items.push(r)}
 }
 delete(r){
  const i=r.slot;if(this.items[i]!==r)return;
  const last=this.items.pop();
  if(last!==r){this.items[i]=last;last.slot=i}
  r.membership=undefined;r.slot=-1;
 }
 clear(){this.items.length=0}
}
// A close cell changes the coverage snapshot of its entire terrain mesh.
// A projector often sees the very same fine receivers and covers none of
// the changed cells. Keep the ordered cohort and signature in that case.
// Always publish *current* receiver objects, including diagnostic stamps.
function sameReceiverList(a,b){
 if(a===b)return true;
 if(a.length!==b.length)return false;
 for(let i=0;i<a.length;i++)if(a[i]!==b[i])return false;
 return true;
}
function unchangedCoverage(previous,bounds,fine,coarse,large){
 if(!sameReceiverList(fine,previous._fineReceivers)||
    !sameReceiverList(large,previous._largeReceivers))return null;
 const old=previous._coarseReceivers;
 if(coarse.length!==old.length)return null;
 let nearby=previous.receivers;
 for(let i=0;i<old.length;i++){
  const a=old[i],b=coarse[i];
  if(a===b)continue;
  if(!a.localCoverage||!b.localCoverage||a.projectionToken!==b.projectionToken||
     a.key!==b.key||a.material.alphaTest>0||b.material.alphaTest>0||
     projectionInput(a,bounds,previous._terrainContact)!==projectionInput(b,bounds,previous._terrainContact))return null;
  if(nearby===previous.receivers)nearby=nearby.slice();
  const index=nearby.indexOf(a);
  if(index<0)return null;
  nearby[index]=b;
 }
 return nearby;
}
class MutableReceiverIndex{
 constructor(T){this.T=T;this.bins=new Map();this.coarseBins=new Map();this.large=new Set();this.memberships=new ReceiverMemberships();this.activeBins=0;this.revision=0;this.largeRevision=0}
 setVisibility(gate,visible){
  if(gate.visible===visible)return;
  gate.visible=visible;
  if(gate.bins.size||gate.large){
   this.revision++;
   if(gate.large)this.largeRevision++;
   for(const bin of gate.bins.keys())bin.revision++;
  }
 }
 add(r,gate=null){
  r.gate=gate;
  // Receiver snapshots are immutable. Preserve their identity across hide/show,
  // but give every rebuilt snapshot a process-unique token, including new caches.
  r.projectionToken??=++receiverToken;
  const b=r.bounds;let x0=Math.floor(b.min.x/32),x1=Math.floor(b.max.x/32),z0=Math.floor(b.min.z/32),z1=Math.floor(b.max.z/32),bins=this.bins;this.revision++;
  // Raster terrain tiles are large but local. A coverage edit on a far tile
  // must not invalidate every projector in the world. A second grid retains
  // the same exact bounds checks with at most 64 memberships per receiver.
  // Close terrain follows the camera. Keep those 64 m cells in the
  // terrain tier so a coverage swap doesn't invalidate the sorted 32 m
  // model lists. Both tiers still apply the exact 3D bounds test.
  if((x1-x0+1)*(z1-z0+1)>64||r.mesh?.userData?.closeTerrain){
   bins=this.coarseBins;x0=Math.floor(b.min.x/256);x1=Math.floor(b.max.x/256);z0=Math.floor(b.min.z/256);z1=Math.floor(b.max.z/256);
   if((x1-x0+1)*(z1-z0+1)>64){this.large.add(r);if(gate)gate.large++;this.largeRevision++;this.memberships.set(r,null);return}
  }
  const single=x0===x1&&z0===z1,keys=single?null:[];let membership;
  for(let z=z0;z<=z1;z++)for(let x=x0;x<=x1;x++){
   const key=receiverBinKey(x,z);let bin=bins.get(key);if(!bin){bin={receivers:new Set(),revision:0};bins.set(key,bin)}if(!bin.receivers.size&&bins===this.bins)this.activeBins++;bin.receivers.add(r);bin.list=null;bin.revision++;
   if(single)membership=bin.single??={bins,keys:[key]};else keys.push(key);
   if(gate)gate.bins.set(bin,(gate.bins.get(bin)||0)+1);
  }this.memberships.set(r,membership??{bins,keys});
 }
 remove(r){
  const membership=this.memberships.get(r);if(membership===undefined)return;this.revision++;this.memberships.delete(r);
  const gate=r.gate;r.gate=null;
  if(membership===null){this.large.delete(r);if(gate)gate.large--;this.largeRevision++;return}
  if(membership)for(const key of membership.keys){const bin=membership.bins.get(key);bin.receivers.delete(r);bin.list=null;bin.revision++;
   if(gate){const n=gate.bins.get(bin);if(n===1)gate.bins.delete(bin);else gate.bins.set(bin,n-1)}
   if(!bin.receivers.size){if(membership.bins===this.bins)this.activeBins--;membership.bins.delete(key)}}
 }
 dependenciesCurrent(dependencies,bins){for(const[key,[bin,revision]]of dependencies){const current=bins.get(key);if(current!==bin||(current?.revision||0)!==revision)return false}return true}
 query(items,heightScale=1,previous=null){
  // The caller supplies a previous query only after comparing every projector
  // input. Receiver changes do not move its projection volumes. Retain each
  // grid tier independently: a terrain coverage change must not rescan and
  // sort thousands of unchanged fine-grid model receivers.
  const reusable=previous?._receiverIndex===this&&previous._globalRevision===null;
  const bounds=reusable?previous._projectorBounds:items.map(item=>decalProjector(this.T,item,heightScale).bounds),sort=items=>[...items].sort((a,b)=>a.key.localeCompare(b.key));
  let fullScan=false;for(const b of bounds)if((Math.floor(b.max.x/32)-Math.floor(b.min.x/32)+1)*(Math.floor(b.max.z/32)-Math.floor(b.min.z/32)+1)>this.activeBins+this.coarseBins.size){fullScan=true;break}
  let fine=[],coarse=[],large=[],dependencies=[],coarseDependencies=[],nearby,unchanged=false;
  if(fullScan){
   const found=new Set();for(const b of bounds)for(const r of this.memberships.keys())if(r.gate?.visible!==false&&!found.has(r)&&r.bounds.intersectsBox(b))found.add(r);nearby=sort(found);
  }else{
   const collect=(bins,size)=>{const found=new Set(),deps=new Map();for(const b of bounds){const x0=Math.floor(b.min.x/size),x1=Math.floor(b.max.x/size),z0=Math.floor(b.min.z/size),z1=Math.floor(b.max.z/size);for(let z=z0;z<=z1;z++)for(let x=x0;x<=x1;x++){
    const key=receiverBinKey(x,z),bin=bins.get(key);
     if(!deps.has(key))deps.set(key,[bin,bin?.revision||0]);
     if(!bin)continue;
     // Adjacent projectors revisit the same bin. Only membership changes
     // invalidate its packed view. Bounds and visibility are still live.
     const list=bin.list??=[...bin.receivers];
     for(let i=0;i<list.length;i++){
      const r=list[i];
      if(r.gate?.visible!==false&&r.bounds.intersectsBox(b))found.add(r);
     }
   }}return{receivers:sort(found),dependencies:[...deps]}};
   if(reusable&&this.dependenciesCurrent(previous._binDependencies,this.bins)){fine=previous._fineReceivers;dependencies=previous._binDependencies}
   else{const q=collect(this.bins,32);fine=q.receivers;dependencies=q.dependencies}
   if(reusable&&this.dependenciesCurrent(previous._coarseDependencies,this.coarseBins)){coarse=previous._coarseReceivers;coarseDependencies=previous._coarseDependencies}
   else{const q=collect(this.coarseBins,256);coarse=q.receivers;coarseDependencies=q.dependencies}
   if(reusable&&previous._largeRevision===this.largeRevision)large=previous._largeReceivers;
   else{const found=new Set();for(const b of bounds)for(const r of this.large)if(r.gate?.visible!==false&&!found.has(r)&&r.bounds.intersectsBox(b))found.add(r);large=sort(found)}
   if(reusable){
    nearby=unchangedCoverage(previous,bounds,fine,coarse,large);
    unchanged=!!nearby;
   }
   if(!unchanged){
    // Each receiver belongs to exactly one tier. Merge their already sorted
    // lists without sorting/copying a material cohort from scratch.
    nearby=[];let a=0,b=0,c=0;
    while(a<fine.length||b<coarse.length||c<large.length){let next=a<fine.length?fine[a]:null,tier=0;if(b<coarse.length&&(!next||coarse[b].key.localeCompare(next.key)<0)){next=coarse[b];tier=1}if(c<large.length&&(!next||large[c].key.localeCompare(next.key)<0)){next=large[c];tier=2}nearby.push(next);if(tier===0)a++;else if(tier===1)b++;else c++}
   }
  }
  // Production only needs exact snapshot identity. Serializing every matrix
  // into each nearby decal query allocated 138 MB in a five-second real-map pan.
  // Keep the verbose signature lazy for diagnostics/full-reconstruction parity.
  let signature;
  const contact=items.length===1&&nearby.length>=128?
    (reusable&&previous._terrainContact||{inverse:decalProjector(this.T,items[0],heightScale).inverse,identity:new this.T.Matrix4(),cells:new WeakMap()}):null;
  return{receivers:nearby,_terrainContact:contact,projectionSignature:unchanged?previous.projectionSignature:projectionStamp(nearby,bounds,heightScale,contact),get signature(){return signature??=`${heightScale}|${nearby.map(r=>r.signature).join(';')}`},_receiverIndex:this,_projectorBounds:bounds,_fineReceivers:fine,_coarseReceivers:coarse,_largeReceivers:large,_binDependencies:dependencies,_coarseDependencies:coarseDependencies,_largeRevision:this.largeRevision,_globalRevision:fullScan?this.revision:null};
 }
 isQueryCurrent(query){
  if(query?._receiverIndex!==this)return false;if(query._globalRevision!==null)return query._globalRevision===this.revision;if(query._largeRevision!==this.largeRevision)return false;
  return this.dependenciesCurrent(query._binDependencies,this.bins)&&this.dependenciesCurrent(query._coarseDependencies,this.coarseBins);
 }
 snapshot(){return{query:(items,heightScale,previous)=>this.query(items,heightScale,previous),isQueryCurrent:query=>this.isQueryCurrent(query)}}
 dispose(){this.bins.clear();this.coarseBins.clear();this.large.clear();this.memberships.clear();this.activeBins=0}
}
export class DecalReceiverCache{
 constructor(){this.stamp=[];this.index=null;this.revision=0;this.checks=0;this.builds=0;this.meshBuilds=0;this.meshReuses=0;this.records=new Map();this.dynamic=new Set();this.chunks=new Map();this.spatial=null;this.sequence=0;this.staticSkips=0}
 visitor(system,generation){
  return (mesh,chunk,activeParent=true,owner=null)=>{
   let record=this.records.get(mesh);
   if(!record){record={mesh,receivers:[],active:false};this.records.set(mesh,record)}
   if(record.owner!==owner){
    // A remove/re-add in one turn can put a source in a fresh family
    // before the old family is swept. Never retain the previous gate.
    if(record.active){for(const r of record.receivers)this.spatial.remove(r);record.active=false}
    if(owner)this.dynamic.delete(record);else this.dynamic.add(record);
    record.owner=owner;
   }
   record.seen=generation;
   const active=activeParent&&receives(mesh)&&!!mesh.geometry?.getAttribute('position')?.count;
   if(!active){if(record.active){for(const r of record.receivers)this.spatial.remove(r);record.active=false}return}
   if(receiverStateChanged(record,mesh,chunk)){
    const rebuilt=meshReceivers(system.THREE,mesh,chunk);
    const coverage=localCoverage(mesh);
    if(coverage&&rebuilt.length===1){
     const prior=record.receivers[0];
     if(prior?.localCoverage?.source===coverage&&!receiverStateChanged(record,mesh,chunk,true))
      rebuilt[0].projectionToken=prior.projectionToken;
     const attribute=mesh.geometry.attributes.scraplabCloseCovered;
     rebuilt[0].localCoverage={source:coverage,attribute,version:attribute.version,
      covered:coverage.ranges.filter(range=>attribute.array[range.start]>.5)};
    }
    if(record.active)for(const r of record.receivers)this.spatial.remove(r);
    captureReceiverState(record,mesh,chunk);
     record.rasterMaterial=coverage?rasterProjectionMaterial(mesh.material):null;
     record.receivers=rebuilt;record.active=false;this.meshBuilds++;
   }else this.meshReuses++;
   if(!record.active){for(const r of record.receivers)this.spatial.add(r,owner?.gate);record.active=true}
  };
 }
 primeTerrain(system){
  // Seed just the broad terrain before the first atlas can need the
  // receiver grid. The first query always finishes and validates the full
  // index, even when an update overtakes this optional preparation.
  const surface=system.terrain?.surface;
  if(this.spatial||!surface?.children.length||this.terrainTimer!=null)return;
  let cursor=0;
  const step=()=>{
   this.terrainTimer=null;
   if(this.index||system.disposed||!system.streamingActive||system.terrain?.surface!==surface)return;
   const start=performance.now();
   this.spatial??=new MutableReceiverIndex(system.THREE);
   surface.updateWorldMatrix(true,false);
   const visit=this.visitor(system,this.sequence);
   while(cursor<surface.children.length){
    const mesh=surface.children[cursor++];
    mesh.updateWorldMatrix(false,false);
    visit(mesh);
    if(performance.now()-start>=1)break;
   }
   if(cursor<surface.children.length)this.terrainTimer=setTimeout(step,0);
  };
  this.terrainTimer=setTimeout(step,0);
 }
 cancelTerrainPrime(){
  if(this.terrainTimer!=null){clearTimeout(this.terrainTimer);this.terrainTimer=null}
 }
 update(system){
  this.cancelTerrainPrime();
  this.spatial??=new MutableReceiverIndex(system.THREE);const before=this.spatial.revision,generation=++this.sequence;
  const drop=record=>{
   if(record.active)for(const r of record.receivers)this.spatial.remove(r);
   this.records.delete(record.mesh);this.dynamic.delete(record);
  };
  const visit=this.visitor(system,generation);
  for(const parent of[system.terrain?.surface,system.terrain?.closeSurface])if(parent){parent.updateWorldMatrix(true,true);for(const mesh of parent.children)visit(mesh)}
  for(const chunk of system.chunks?.values()||[])if(!chunk.disposed){
   const group=chunk.group,active=!!group?.visible,meshes=chunk.meshes;
   if(!meshes.staticModels){
    if(active)group.updateWorldMatrix(true,true);
    for(const mesh of meshes)visit(mesh,chunk,active);
    continue;
   }
   // Finalized models change visibility as an entire chunk/family. Retain
   // immutable world bounds in their bins and invalidate just those bins.
   // Addition-only publication extends the ordered array. Removal replaces
   // it, requiring a membership audit even while this family is hidden.
   const visible=active&&effectiveVisible(group),revision=system.renderBatcher?.transformRevision;
   if(visible)group.updateWorldMatrix(true,false);
   const indexFamily=(key,family,shown)=>{
    let state=this.chunks.get(key);
    if(!state){state={members:[],extent:0,gate:{visible:false,bins:new Map(),large:0}};this.chunks.set(key,state)}
    state.seen=generation;
    this.spatial.setVisibility(state.gate,shown);
    const changed=family?state.members!==family.ordered:
     state.meshes!==meshes||state.revision!==meshes.modelRevision;
    const models=family?(family.ordered??=[...family.members]):changed?[...meshes.staticModels]:state.members;
    if(changed){
     const current=family?.members||meshes.staticModels;
     for(const mesh of state.members)if(!current.has(mesh)){
      const r=this.records.get(mesh);
      if(r?.owner===state)drop(r);
     }
     state.members=models;state.extent=0;
     state.revision=meshes.modelRevision;state.meshes=meshes;
    }
    if(!shown)return;
    const worldChanged=!state.world?.equals(group.matrixWorld);
    if(worldChanged){
     if(state.world)state.world.copy(group.matrixWorld);else state.world=group.matrixWorld.clone();
    }
    if(worldChanged||state.transforms!==revision||state.force!==this.force||
       state.alpha!==system.lastAppliedFadeAlpha)state.extent=0;
    this.staticSkips+=state.extent;
    for(let i=state.extent;i<models.length;i++){
     const mesh=models[i];mesh.updateWorldMatrix(false,false,true);
     visit(mesh,chunk,true,state);
    }
    state.extent=models.length;state.transforms=revision;
    state.force=this.force;state.alpha=system.lastAppliedFadeAlpha;
   };
   if(meshes.staticFamilies){
    for(const [name,family]of meshes.staticFamilies)
     indexFamily(family,family,visible&&system.visibleFamilies.has(name));
    if(meshes.proxyFamilies)for(const [name,family]of meshes.proxyFamilies)
     indexFamily(family,family,visible&&system.visibleFamilies.has(name));
   }else indexFamily(chunk,null,visible);
   for(const mesh of meshes.dynamicReceivers??meshes.other){
    if(excludedReceiver(mesh)||(mesh.userData?.assetFixedProxy&&meshes.proxyFamilies))continue;
    if(active)mesh.updateWorldMatrix(true,false,true);
    visit(mesh,chunk,active);
   }
  }
  for(const [chunk,state]of this.chunks)if(state.seen!==generation){
   for(const mesh of state.members){const r=this.records.get(mesh);if(r?.owner===state)drop(r)}
   this.chunks.delete(chunk);
  }
  for(const record of this.dynamic)if(record.seen!==generation)drop(record);
  this.checks++;if(!this.index||this.spatial.revision!==before){this.index=this.spatial.snapshot();this.revision++;this.builds++}return this.index;
 }
 dispose(){this.cancelTerrainPrime();this.stamp.length=0;this.index=null;this.records.clear();this.dynamic.clear();this.chunks.clear();this.spatial?.dispose();this.spatial=null}
}

// Published model receivers have frozen local transforms and shared geometry.
// Keep small typed snapshots for them instead of recursively updating the whole
// asset scene and copying every world matrix into a heterogeneous stamp. Raw
// buffer-version, geometry, material, instance-count and explicit matrix edits
// are still observed. Other receivers retain the complete polling contract.
function ownedReceiver(mesh){return mesh.userData?.assetExact&&mesh.userData?.assetSharedGeometry&&!mesh.matrixAutoUpdate&&mesh.matrixWorldAutoUpdate&&!Array.isArray(mesh.material)}
export function excludedReceiver(mesh){const d=mesh.userData||{};return d.assetDecal||d.assetDecalProxy||d.assetLiquid||d.assetLiquidDepth||d.assetBakedWater||d.assetBlueprintOutline||d.assetOcclusionOnly||!!mesh.material?.userData?.scraplabLiquidSurface}
function captureOwnedReceiver(mesh,chunk,record={}){
 const g=mesh.geometry,p=g?.attributes.position,coverage=g?.attributes.scraplabCloseCovered;
 Object.assign(record,{mesh,chunk,parent:mesh.parent,visible:mesh.visible,geometry:g,position:p,positionCount:p?.count,positionVersion:p?.version,index:g?.index,indexVersion:g?.index?.version,start:g?.drawRange.start,count:g?.drawRange.count,coverage,coverageVersion:coverage?.version,material:mesh.material,instances:mesh.count,instanceMatrix:mesh.instanceMatrix,instanceVersion:mesh.instanceMatrix?.version});
 if(record.matrix)record.matrix.copy(mesh.matrix);else record.matrix=mesh.matrix.clone();return record;
}
function sameOwnedReceiver(r){
 const m=r.mesh,g=m.geometry,p=g?.attributes.position,c=g?.attributes.scraplabCloseCovered;
 return ownedReceiver(m)&&!excludedReceiver(m)&&m.parent===r.chunk.group&&m.parent===r.parent&&r.chunk.meshes.has(m)&&m.visible===r.visible&&g===r.geometry&&p===r.position&&p?.count===r.positionCount&&p?.version===r.positionVersion&&g?.index===r.index&&g?.index?.version===r.indexVersion&&g?.drawRange.start===r.start&&g?.drawRange.count===r.count&&c===r.coverage&&c?.version===r.coverageVersion&&m.material===r.material&&m.count===r.instances&&m.instanceMatrix===r.instanceMatrix&&m.instanceMatrix?.version===r.instanceVersion&&m.matrix.equals(r.matrix);
}
class SettledDecalInputs{
 constructor(){this.topology=[];this.stamp=[];this.owned=[];this.dynamic=[];this.materials=new Set()}
 scan(system,revision){
  let changed=false,cursor=0;const topology=this.topology,stamp=this.stamp;
  const structural=value=>{if(topology[cursor]!==value){topology[cursor]=value;changed=true}cursor++};
  structural(revision);structural(system.renderBatcher?.revision);structural(system.chunks);
  for(const chunk of system.chunks.values()){structural(chunk);structural(chunk.meshes);structural(chunk.meshes.size);structural(chunk.meshes.modelRevision);structural(chunk.surfaceMeshes);structural(chunk.surfaceMeshes.size)}
  if(cursor!==topology.length)changed=true;topology.length=cursor;
  if(changed){
   this.owned.length=this.dynamic.length=0;this.materials.clear();
   for(const chunk of system.chunks.values()){
    for(const mesh of chunk.meshes.other??chunk.meshes){if(!excludedReceiver(mesh)&&ownedReceiver(mesh)&&mesh.parent===chunk.group){this.owned.push(captureOwnedReceiver(mesh,chunk));this.materials.add(mesh.material)}else this.dynamic.push({mesh,chunk})}
   }
  }
  cursor=0;const check=value=>{if(stamp[cursor]!==value){stamp[cursor]=value;changed=true}cursor++};
  const parent=object=>{check(object);if(!object)return;object.updateWorldMatrix(true,false);for(let p=object;p;p=p.parent){check(p);check(p.visible)}check(null);for(const n of object.matrixWorld.elements)check(n)};
  const dynamic=mesh=>{
   check(mesh);const receiving=receives(mesh);check(receiving);if(!receiving)return;
   // A dynamic/unowned receiver can sit under a different moving parent. r185
   // does not pass parent dirtiness back through updateWorldMatrix(true,false).
   mesh.updateWorldMatrix(true,false,true);const g=mesh.geometry,p=g?.attributes.position,c=g?.attributes.scraplabCloseCovered;
   check(g);check(p);check(p?.count);check(p?.version);check(g?.index);check(g?.index?.version);check(g?.drawRange.start);check(g?.drawRange.count);check(c);check(c?.version);check(mesh.material);check(mesh.material?.side);check(mesh.isInstancedMesh?mesh.count:1);check(mesh.instanceMatrix);check(mesh.instanceMatrix?.version);for(const n of mesh.matrixWorld.elements)check(n);
  };
  check(system.lastAppliedFadeAlpha);check(system.heightScale);check(system.terrain);check(system.root);check(system.streamingActive);for(const family of system.visibleFamilies||[])check(family);check(null);
  for(const group of[system.terrain?.surface,system.terrain?.closeSurface]){parent(group);for(const mesh of group?.children||[])dynamic(mesh);check(null)}
  for(const chunk of system.chunks.values()){check(chunk.disposed);check(chunk.state);parent(chunk.group)}
  for(const r of this.owned)if(!sameOwnedReceiver(r)){changed=true;if(!r.chunk.meshes.has(r.mesh)||!ownedReceiver(r.mesh)||excludedReceiver(r.mesh)||r.mesh.parent!==r.chunk.group)topology.length=0;captureOwnedReceiver(r.mesh,r.chunk,r);this.materials.add(r.mesh.material)}
  for(const material of this.materials){check(material);check(material?.side);check(material?.visible);check(material?.transparent);check(material?.alphaTest);check(material?.depthWrite);check(material?.userData?.scraplabRenderMode);check(material?.userData?.scraplabAssetFadeBase?.depthWrite)}
  for(const {mesh,chunk} of this.dynamic){if(!chunk.meshes.has(mesh)){changed=true;topology.length=0}dynamic(mesh)}
  for(const chunk of system.chunks.values())for(const mesh of chunk.surfaceMeshes)if(mesh.userData.assetDecal){
   check(mesh);check(mesh.visible);check(mesh.userData.decalReceiverSignature);check(mesh.userData.decalWantedSignature);
   const items=mesh.userData.decalItems;check(items);check(items?.length);
   for(const item of items||[]){check(item.stableId);check(item.position?.x);check(item.position?.y);check(item.position?.z);check(item.rotation?.x);check(item.rotation?.y);check(item.rotation?.z);check(item.rotation?.w);check(item.scale?.x);check(item.scale?.y);check(item.scale?.z)}
  }
  if(cursor!==stamp.length)changed=true;stamp.length=cursor;return !changed;
 }
}
function decalsSettled(system,refresh){
 if(refresh.running||system.fetching||system.refining||system.fetchQueue?.length||system.refineQueue?.length||Math.abs((system.visibilityAlpha??1)-(system.transitionTarget??1))>.001)return false;
 for(const chunk of system.chunks.values())if(!chunk.disposed&&(chunk.state==='FETCHING'||chunk.state==='REFINING'))return false;
 return true;
}

// Keep exact projector inputs rather than serializing thousands of nested
// placement objects during every pass. Mutable test/imported data is still
// checked component by component before any spatial query may be reused.
function sameProjectors(query,items,heightScale){
 const a=query?.projectors;
 if(!a||query.scale!==heightScale||a.length!==items.length*11)return false;
 let i=0;
 for(const item of items){
  const p=item.position,r=item.rotation,s=item.scale;
  if(a[i++]!==item.stableId||a[i++]!==p?.x||a[i++]!==p?.y||a[i++]!==p?.z||
     a[i++]!==r?.x||a[i++]!==r?.y||a[i++]!==r?.z||a[i++]!==r?.w||
     a[i++]!==s?.x||a[i++]!==s?.y||a[i++]!==s?.z)return false;
 }
 return true;
}
function projectorInputs(items){
 const a=[];
 for(const item of items){
  const p=item.position,r=item.rotation,s=item.scale;
  a.push(item.stableId,p?.x,p?.y,p?.z,r?.x,r?.y,r?.z,r?.w,s?.x,s?.y,s?.z);
 }
 return a;
}

// A ring chunk can lose priority partway through assembling multiple layers.
// Keep only unpublished work. A new query on resume still owns all validation,
// including local terrain coverage, receiver ordering, and masked materials.
const stageByteLimit=6*1024*1024;
function stampDecalItem(item,definitions){
 const d=definitions.get(item.definitionId);
 return [item,item.color,item.definitionId,item.decalLayer,d,d?.diffuse,d?.atlasColumns,d?.atlasRows,...d?.atlasRegion||[]];
}
export class PausedDecalStages {
 constructor(system){
  this.system=system;this.stages=new Map();this.bytes=0;this.reused=0;
 }
 remove(key,consume=false){
  const record=this.stages.get(key);
  if(!record)return;
  this.stages.delete(key);this.bytes-=record.bytes;
  if(!consume)this.system.disposeOwnedMesh(record.mesh,null,true);
 }
 clear(chunk){
  if(!this.stages.size)return;
  if(chunk){for(const item of chunk.decals||[])this.remove(item);return}
  for(const item of this.stages.keys())this.remove(item);
 }
 hold(chunk,mesh){
  const s=this.system,g=mesh.geometry,items=mesh.userData.decalItems;
  if(!items?.length||mesh.parent||s.disposed||chunk.disposed||s.networkAvailable===false)return false;
  const key=items[0],bytes=(g.index?.array.byteLength||0)+
   Object.values(g.attributes).reduce((n,a)=>n+a.array.byteLength,0)+
   (g.userData.assetFacePlacements?.length||0)*8+mesh.material.length*2048+items.length*256+1536;
  if(bytes>stageByteLimit)return false;
  this.remove(key);
  while(this.bytes+bytes>stageByteLimit||this.stages.size>=384)this.remove(this.stages.keys().next().value);
  this.stages.set(key,{chunk,mesh,bytes,scale:s.heightScale,projectors:projectorInputs(items),
   sources:items.map(item=>stampDecalItem(item,s.definitions))});
  this.bytes+=bytes;
  return true;
 }
 take(chunk,items,texture,signature){
  const key=items[0],record=this.stages.get(key);
  if(!record)return;
  const s=this.system,m=record.mesh;
  const match=record.chunk===chunk&&m.userData.decalTexture===texture&&
   m.userData.decalReceiverSignature===signature&&sameProjectors(record,items,s.heightScale)&&
   items.every((item,i)=>{
    const before=record.sources[i],after=stampDecalItem(item,s.definitions);
    return before.length===after.length&&before.every((v,j)=>v===after[j]);
   });
  this.remove(key,match);
  if(match){this.reused++;return m}
 }
}

export class DecalProjectionRefresh{
 constructor(system){this.system=system;this.signature='';this.version=0;this.running=false;this.nextCheck=0;this.disposed=false;this.refreshes=0;this.failures=0;this.receivers=new DecalReceiverCache();this.queries=new WeakMap();this.inputRevision=0;this.settledInputs=null;this.settledReady=false;this.settledSkips=0;this.projector=new DecalProjectionWorkers(system.THREE,projectDecalGeometry)}
 project(items,definitions,receivers,heightScale,cancelled){
  // A ring chunk may have no active receiver yet. Keep the normal empty
  // result and its dependency signature, without serializing an empty job.
  if(receivers.length===0)return Promise.resolve(this.disposed||cancelled?.()?null:buildProjection(this.system.THREE,[]));
  return this.projector.run(items,definitions,receivers,heightScale,
   guardCoverage(this.system.THREE,items,receivers,heightScale,cancelled))
 }
 // Owners call this before publishing/removing geometry. In-place buffer edits
 // must also bump attribute versions, as required by Three's rendering contract.
 invalidate(membership=false){
  this.inputRevision++;this.settledReady=false;
  if(!membership){this.scan=null;this.receivers.force=this.inputRevision;}
 }
 update(now=performance.now()){
  if(this.disposed)return;this.projector.noteView(this.system.view,now);
  // A full moving view can have hundreds of projectors. Budget its query
  // pass across animation frames within the normal refresh cadence. Keep the
  // old projection visible until each complete chunk can publish atomically.
  if(this.scan){this.continueScan(performance.now()+1.5);return}
  if(now<this.nextCheck)return;this.nextCheck=now+200;
  const deadline=performance.now()+1.5;
  const system=this.system;if(!system.chunks?.size){this.receivers.dispose();this.queries=new WeakMap();this.settledInputs=null;this.settledReady=false;return}
  // No receiver traversal or spatial grid is needed in views without decals.
  let visibleDecal=false;for(const chunk of system.chunks.values()){if(chunk.disposed||!chunk.group.visible)continue;for(const mesh of chunk.surfaceMeshes)if(mesh.visible&&mesh.userData.assetDecal){visibleDecal=true;break}if(visibleDecal)break}if(!visibleDecal){if(this.receivers.index){this.receivers.dispose();this.queries=new WeakMap()}this.settledInputs=null;this.settledReady=false;return}
  const settled=decalsSettled(system,this);if(settled){this.settledInputs??=new SettledDecalInputs();const unchanged=this.settledInputs.scan(system,this.inputRevision);if(unchanged&&this.settledReady){this.settledSkips++;return}}this.settledReady=false;
  const receiverIndex=this.receivers.update(system);
  this.scan={receiverIndex,pending:[],settled,chunks:[...system.chunks.values()],
   at:0,revision:this.inputRevision,receiverRevision:this.receivers.revision};
  this.continueScan(this.scan.chunks.length>=12?deadline:Infinity);
 }
 continueScan(deadline){
  const system=this.system,scan=this.scan,{receiverIndex,pending}=scan;
  while(scan.at<scan.chunks.length){
   const chunk=scan.chunks[scan.at++];
   if(chunk.disposed||!chunk.group.visible)continue;
   const jobs=[];
   for(const mesh of chunk.surfaceMeshes){
    if(!mesh.userData.assetDecal||!mesh.visible)continue;
    const items=mesh.userData.decalItems;
    // Placements normally remain immutable, but include projector inputs so a
    // moved/resized projector also invalidates its query without a receiver edit.
    let query=this.queries.get(mesh);
    const same=sameProjectors(query,items,system.heightScale);
    if(!same||(receiverIndex.isQueryCurrent?!receiverIndex.isQueryCurrent(query):query.revision!==this.receivers.revision)){
     const previous=same?query:null;
     query=receiverIndex.query(items,system.heightScale,previous);
     query.revision=this.receivers.revision;query.scale=system.heightScale;
     query.projectors=previous?.projectors??projectorInputs(items);this.queries.set(mesh,query);
    }
    const nearby=query.receivers,signature=query.projectionSignature??query.signature;
    mesh.userData.decalWantedSignature=signature;
    if(mesh.userData.decalReceiverSignature===signature)continue;
    // Keep the first visible projection while nearby chunks replace their
    // proxies. Reproject once they finish, rather than repeatedly cancelling
    // whole batches for each intermediate model/material arrival. Unrelated
    // streaming does not delay a local correction or terrain/layer change.
    const loading=c=>c?.state==='FETCHING'||c?.state==='REFINING';
    if(loading(chunk)||nearby.some(r=>loading(r.chunk)))continue;
    jobs.push({mesh,receivers:nearby,signature});
   }
   if(jobs.length)pending.push({chunk,jobs});
   if(scan.at<scan.chunks.length&&performance.now()>=deadline)return;
  }
  this.scan=null;
  if(!this.running&&pending.length){
   const ready=pending.filter(({chunk})=>!chunk.disposed&&chunk.group.visible);
   if(ready.length){this.version++;this.run(ready)}
  }else if(scan.settled&&!pending.length&&scan.revision===this.inputRevision&&
    scan.receiverRevision===this.receivers.revision)this.settledReady=true;
 }
 async run(pending){
  this.running=true;const s=this.system,staged=[];
  try{
   for(const {chunk,jobs} of pending){
    let stale=false;
    // Submit at most one job per available lane. Wait for both outcomes
    // before committing anything, including when a replacement is cancelled.
    // Always publish in original order to preserve transparent draw ordering.
    for(let i=0;i<jobs.length&&!stale;){
     const width=this.projector.concurrency?.()||1,slice=jobs.slice(i,i+width);
     i+=slice.length;
     const outcomes=await Promise.allSettled(slice.map(async({mesh,receivers,signature})=>{
      const cancelled=()=>this.disposed||chunk.disposed||!chunk.meshes.has(mesh)||mesh.userData.decalWantedSignature!==signature;
      return this.project(mesh.userData.decalItems,s.definitions,receivers,s.heightScale,cancelled);
     }));
     try{
      for(let k=0;k<outcomes.length;k++){
       const {mesh,signature}=slice[k],outcome=outcomes[k];
       if(outcome.status==='rejected')throw outcome.reason;
       const result=outcome.value;
       if(!result||this.disposed||chunk.disposed||!chunk.meshes.has(mesh)||mesh.userData.decalWantedSignature!==signature){stale=true;break}
       result.masks=coalesceProjectedDecalGroups(result.geometry,result.masks);
       retainDecalReceivers(s,chunk,result.masks);
       const materials=projectedDecalMaterials(s.THREE,mesh.userData.decalTexture,result.masks,result.geometry);
       staged.push({mesh,signature,geometry:result.geometry,materials});
       outcome.value=null;
      }
     }finally{for(const outcome of outcomes)outcome.value?.geometry.dispose()}
    }
    if(!stale&&!this.disposed&&!chunk.disposed)await warmProjectedDecals(s,staged);
    stale=stale||this.disposed||chunk.disposed||staged.some(i=>!chunk.meshes.has(i.mesh)||i.mesh.userData.decalWantedSignature!==i.signature);
    for(const {mesh,geometry,materials,signature} of staged){
     if(stale){geometry.dispose();for(const m of materials)m.dispose();continue}
     s.renderBatcher?.forgetDrawBounds?.(chunk.group);
     mesh.geometry.dispose();for(const m of Array.isArray(mesh.material)?mesh.material:[mesh.material])m.dispose();mesh.geometry=geometry;mesh.material=materials;s.applyMeshFade?.(mesh);mesh.userData.assetFacePlacements=geometry.userData.assetFacePlacements;mesh.userData.decalReceiverSignature=signature;mesh.userData.decalProjectionVersion=this.version;this.refreshes++;
    }
    staged.length=0;
    if(this.disposed)return;
    await pause();
   }
  }catch(error){this.failures++;console.warn('Projected decals retained their previous geometry:',error);this.nextCheck=performance.now()+2000}
  finally{for(const item of staged){item.geometry.dispose();for(const m of item.materials)m.dispose()}this.running=false}
 }
 dispose(){this.disposed=true;this.scan=null;this.version++;this.projector.dispose();this.receivers.dispose();this.queries=new WeakMap();this.settledInputs=null;this.settledReady=false}
}
