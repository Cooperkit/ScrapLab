import {sectionBlockMatrix} from './block-section.js';

// A placement page may batch thousands of shapes. Three's InstancedMesh
// normally multiplies a matrix and runs Mesh.raycast on each instance. Its
// first rejection is a world sphere. Cache that sphere for fixed placements
// only, and run the original triangle test in original order for survivors.
const MIN_COUNT=8;
const byDistance=(a,b)=>a.distance-b.distance;

// One parent sphere can span a screen even when every member is outside.
// Mark only fixed asset surfaces and the flat marker planes that use their
// instance matrices directly. Test the actual transformed local box against
// each plane, including reflected, anisotropic or sheared instances.
function placementBox(mesh){
 const m=mesh.matrixWorld.elements,g=mesh.geometry,s=g.scraplabSectionBounds,
  attr=mesh.instanceMatrix,a=attr?.array,box=g.boundingBox;
 if(!box||!s||s.box!==box||s.pos!==g.attributes.position||s.pos.version!==s.v||
    g.index!==s.index||s.iv!==g.index?.version||s.start!==g.drawRange.start||s.count!==g.drawRange.count||
    mesh.material?.displacementMap||mesh.morphTexture||!a||attr.itemSize!==16||mesh.count>attr.count||
    m[0]!==1||m[5]!==1||m[10]!==1||m[15]!==1||m[12]||m[13]||m[14]||
    m[1]||m[2]||m[3]||m[4]||m[6]||m[7]||m[8]||m[9]||m[11])return null;
 return box;
}
// Test a box in placement space. Projecting its actual three axes also
// covers signed scale, off-centre pivots and shear.
function insidePlacement(frustum,a,i,x,y,z,dx,dy,dz){
 for(let j=0;j<6;j++){
  const p=frustum.planes[j],n=p.normal;
  const d=x*n.x+y*n.y+z*n.z+p.constant;
  if(d>=-.06)continue;
  const radius=dx*Math.abs(n.x*a[i]+n.y*a[i+1]+n.z*a[i+2])+
   dy*Math.abs(n.x*a[i+4]+n.y*a[i+5]+n.z*a[i+6])+
   dz*Math.abs(n.x*a[i+8]+n.y*a[i+9]+n.z*a[i+10]);
  if(d+radius<-.06)return false;
 }
 return true;
}
function visiblePlacementGroup(frustum){
 const box=placementBox(this);
 if(!box)return true;
 const a=this.instanceMatrix.array;
 const l=box.min,h=box.max,cx=(l.x+h.x)*.5,cy=(l.y+h.y)*.5,cz=(l.z+h.z)*.5;
 const dx=(h.x-l.x)*.5,dy=(h.y-l.y)*.5,dz=(h.z-l.z)*.5;
 if(!(dx>=0&&dy>=0&&dz>=0))return true;
 for(let i=0,end=this.count*16;i<end;i+=16){
  const x=a[i]*cx+a[i+4]*cy+a[i+8]*cz+a[i+12];
  const y=a[i+1]*cx+a[i+5]*cy+a[i+9]*cz+a[i+13];
  const z=a[i+2]*cx+a[i+6]*cy+a[i+10]*cz+a[i+14];
  if(insidePlacement(frustum,a,i,x,y,z,dx,dy,dz))return true;
 }
 return false;
}
// For an immutable placement only. An interior sphere can clear the
// member test when a real transformed member centre is inside it. Compute
// this from the box, without assuming artist bounds are centred or tight.
export function placementPointInSphere(mesh,sphere,points=null,i=0){
 if(mesh.scraplabFrustumTest!==visiblePlacementGroup||!mesh.count)return false;
 const box=mesh.geometry.boundingBox,a=mesh.instanceMatrix.array;
 if(!box||!a||a.length<16||!(sphere.radius>=0))return false;
 const l=box.min,h=box.max,cx=(l.x+h.x)*.5,cy=(l.y+h.y)*.5,cz=(l.z+h.z)*.5;
 const px=a[0]*cx+a[4]*cy+a[8]*cz+a[12];
 const py=a[1]*cx+a[5]*cy+a[9]*cz+a[13];
 const pz=a[2]*cx+a[6]*cy+a[10]*cz+a[14];
 if(points){points[i]=px;points[i+1]=py;points[i+2]=pz}
 const x=px-sphere.center.x,y=py-sphere.center.y,z=pz-sphere.center.z;
 return x*x+y*y+z*z<=sphere.radius*sphere.radius;
}
export function installPlacementCull(mesh,plane=false){
 if(!mesh.isInstancedMesh||mesh.morphTexture||(!plane&&!mesh.userData?.assetStaticPlacement))return;
 const g=mesh.geometry,p=g.attributes?.position;
 if(!p||p.itemSize!==3||p.isInstancedBufferAttribute||g.morphAttributes?.position)return;
 if(plane&&!g.boundingBox)g.computeBoundingBox();
 if(!g.boundingBox)return;
 g.scraplabSectionBounds??={pos:p,v:p.version,index:g.index,iv:g.index?.version,
    box:g.boundingBox,start:g.drawRange.start,count:g.drawRange.count};
 if(plane||mesh.count>1)mesh.scraplabFrustumTest=visiblePlacementGroup;
}

export class PlacementRays {
 constructor(T){
  this.T=T;
  this.records=new WeakMap();
  this.local=new T.Matrix4();
  this.world=new T.Matrix4();
  this.sphere=new T.Sphere();
  this.scratch=new T.Mesh();
  this.scratch.material=null;
  this.scratch.geometry=null;
  this.parts=[];
 }
 prepare(mesh){
  const T=this.T;
  if(!mesh.isInstancedMesh||(mesh.count<MIN_COUNT&&!mesh.scraplabBoxPlanes)||
     !(mesh.userData.assetStaticPlacement||mesh.userData.assetFixedProxy)||
     mesh.raycast!==T.InstancedMesh.prototype.raycast||mesh.morphTexture||
     !mesh.material||mesh.getMatrixAt!==T.InstancedMesh.prototype.getMatrixAt)return null;
  const g=mesh.geometry,mat=mesh.instanceMatrix;
  if(!g.boundingSphere)g.computeBoundingSphere();
  const bound=g.boundingSphere;
  if(!bound||!Number.isFinite(bound.radius)||bound.radius<0)return null;
  const prior=this.records.get(mesh);
  if(prior&&prior.g===g&&prior.mat===mat&&prior.array===mat.array&&prior.v===mat.version&&
     prior.count===mesh.count&&prior.world.equals(mesh.matrixWorld)&&prior.bound.equals(bound))return prior;
  const centers=new Float64Array(mesh.count*4),s=this.sphere;
  for(let i=0,j=0;i<mesh.count;i++,j+=4){
   mesh.getMatrixAt(i,this.local);
   this.world.multiplyMatrices(mesh.matrixWorld,this.local);
   s.copy(bound).applyMatrix4(this.world);
   centers[j]=s.center.x;centers[j+1]=s.center.y;centers[j+2]=s.center.z;
   centers[j+3]=s.radius*s.radius;
  }
  const record={g,mat,array:mat.array,v:mat.version,count:mesh.count,world:mesh.matrixWorld.clone(),bound:bound.clone(),centers};
  this.records.set(mesh,record);
  return record;
 }
 intersect(caster,objects){
  const hits=[],ray=caster.ray,s=this.sphere,m=this.scratch,parts=this.parts;
  const {x:ox,y:oy,z:oz}=ray.origin,{x:dx,y:dy,z:dz}=ray.direction;
  const unit=Math.abs(ray.direction.lengthSq()-1)<1e-12;
  try{
   for(const mesh of objects){
    if(!mesh.layers.test(caster.layers))continue;
    const record=unit&&this.prepare(mesh);
    if(!record){mesh.raycast(caster,hits);continue}
    if(!mesh.boundingSphere)mesh.computeBoundingSphere();
    if(!ray.intersectsSphere(s.copy(mesh.boundingSphere).applyMatrix4(mesh.matrixWorld)))continue;
    m.material=mesh.material;m.geometry=mesh.geometry;
    const a=record.centers;
    for(let j=0;j<a.length;j+=4){
     const x=a[j]-ox,y=a[j+1]-oy,z=a[j+2]-oz;
     const t=Math.max(0,x*dx+y*dy+z*dz),square=x*x+y*y+z*z;
     // Round-off at tangency must never suppress an exact triangle hit.
     if(square-t*t>a[j+3]+(1+square)*1e-10)continue;
     const id=j>>>2;
     mesh.getMatrixAt(id,this.local);
     if(mesh.scraplabBoxPlanes&&!sectionBlockMatrix(this.local,mesh.scraplabBoxPlanes))continue;
     m.matrixWorld.multiplyMatrices(mesh.matrixWorld,this.local);
     m.raycast(caster,parts);
     for(const hit of parts){hit.instanceId=id;hit.object=mesh;hits.push(hit)}
     parts.length=0;
    }
   }
  }finally{
   m.geometry=null;m.material=null;parts.length=0;
  }
  return hits.sort(byDistance);
 }
}

// Compact draw commands, never pick meshes. A cohort can cover several
// floors even when each individual model is small. Test the same certified
// transformed local boxes as the whole-source reject. Retain ambiguous
// instances in source order and reuse the list until membership changes.
function restoreAll(r){
 if(!r.members)return false;
 r.members=null;
 return true;
}
export function filterPlacementDraw(r,frustum,top,bottom){
 const obj=r.source;
 if((!frustum&&top===Infinity&&bottom===-Infinity)||obj.scraplabFrustumTest!==visiblePlacementGroup||
    !obj.frustumCulled||!obj.userData.assetStaticPlacement||obj.count!==r.count)return restoreAll(r);
 const box=placementBox(obj);
 if(!box)return restoreAll(r);
 const a=obj.instanceMatrix.array,l=box.min,h=box.max;
 const cx=(l.x+h.x)*.5,cy=(l.y+h.y)*.5,cz=(l.z+h.z)*.5;
 const dx=(h.x-l.x)*.5,dy=(h.y-l.y)*.5,dz=(h.z-l.z)*.5;
 if(!(dx>=0&&dy>=0&&dz>=0))return restoreAll(r);
 let ids=r.members,n=0,changed=false;
 for(let j=0,i=0;j<r.count;j++,i+=16){
  const y=a[i+1]*cx+a[i+5]*cy+a[i+9]*cz+a[i+13];
  const v=dx*Math.abs(a[i+1])+dy*Math.abs(a[i+5])+dz*Math.abs(a[i+9]);
  let outside=y-v>top+.06||y+v<bottom-.06;
  if(!outside&&frustum){
   const x=a[i]*cx+a[i+4]*cy+a[i+8]*cz+a[i+12];
   const z=a[i+2]*cx+a[i+6]*cy+a[i+10]*cz+a[i+14];
   outside=!insidePlacement(frustum,a,i,x,y,z,dx,dy,dz);
  }
  if(outside){
   if(!ids){
    ids=r.memberStorage??=new Uint32Array(r.count);
    for(let q=0;q<n;q++)ids[q]=q;
    changed=true;
   }
   continue;
  }
  if(ids&&ids[n]!==j){ids[n]=j;changed=true}
  n++;
 }
 if(n===r.count)return restoreAll(r);
 r.members=ids;changed||=r.memberCount!==n;r.memberCount=n;
 return changed;
}
