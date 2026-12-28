import {componentRoutes,EffectReservations,field,point} from './effect-data.js';

// The event scenery moves through the arena. Inspect it at the saved time
// using its real geometry. Track origins can be 11 km from the visible rock.
// The registry's section control hulls guide streaming. Once geometry exists,
// Three tests each installed submesh using its own transformed bounds.
const TERRAIN_LIMIT=256*1024*1024;
const idOf=o=>field(o,'id');

function interval(p,min,max){return Math.max(0,min-p,p-max)}
export function nearbySections(sections,x,y,z,span,high,overlap){
 const candidates=[];
 for(const s of sections){
  const distance=Math.hypot(interval(x,s.Low.X,s.High.X),interval(y,s.Low.Y,s.High.Y),interval(z,s.Low.Z,s.High.Z));
  // Once decoded, the real shell may fall short of a path or extend
  // beyond it. Avoid queuing a known empty section over a visible neighbour.
  const hit=overlap?.(s.Shell);
  if(hit===false||hit==null&&distance>Math.max(256,span*1.4))continue;
  const center=Math.hypot(x-s.Point.X,y-s.Point.Y,z-s.Point.Z);
  candidates.push({s,distance,center});
 }
 return candidates.sort((a,b)=>a.distance-b.distance||a.center-b.center||a.s.Id-b.s.Id)
  .slice(0,high?2:1).map(item=>item.s.Shell);
}

export class SavedTrackScenery{
 constructor(fx,manifest,terrain){
  this.fx=fx;this.terrain=terrain;
  this.anchors=new Map(field(manifest,'trackShells').map(p=>[idOf(p),p]));
  this.sections=terrain.extent.Track.Sections;
  this.active=new Map();this.failed=new Set();this.wanted=[];
  this.memory=new EffectReservations(fx.resources);
  this.errors=0;this.regions=new Map();
  this.volume=new fx.T.Frustum();this.matrix=new fx.T.Matrix4();
  this.inView=box=>{
   const b=this.bounds;
   return this.perspective?this.volume.intersectsBox(box):
    box.max.x>=b.x0&&box.min.x<=b.x1&&box.max.z>=-b.y1&&box.min.z<=-b.y0;
  };
  this.overlap=id=>{
   const boxes=this.regions.get(id);
   if(!boxes)return;
   return boxes.some(this.inView);
  };
 }
 update(bounds,quality,visible,focus,camera){
  if(this.disposed)return;
  this.bounds=bounds;this.perspective=!!camera?.isPerspectiveCamera;
  if(this.perspective){
   camera.updateMatrixWorld();
   this.volume.setFromProjectionMatrix(this.matrix.multiplyMatrices(camera.projectionMatrix,camera.matrixWorldInverse));
  }
  const centerX=focus?.x??(bounds.x0+bounds.x1)*.5;
  const centerY=focus?-focus.z:(bounds.y0+bounds.y1)*.5;
  const span=Math.min(2400,Math.max(bounds.x1-bounds.x0,bounds.y1-bounds.y0));
  const next=visible?nearbySections(this.sections,centerX,centerY,focus?.y??this.terrain.planeZ,span,quality==='HIGH',this.overlap):[];
  const moved=next.length!==this.wanted.length||next.some((v,i)=>v!==this.wanted[i]);
  this.wanted=next;
  if(moved){
   this.blocked=null;
   for(const [id,b] of this.active)if(!this.wanted.includes(id)){
    this.active.delete(id);this.release(b);
   }
  }
  if(visible)for(const [id,b] of this.active)this.show(b,this.regions.get(id));
  if(!this.loading&&visible)this.pump();
 }
 // A tunnel sphere can be kilometres across. Retain a per-part box test.
 show(b,boxes){
  for(let i=0;i<b.meshes.length;i++)b.meshes[i].visible=this.inView(boxes[i]);
 }
 release(b){
  this.memory.release(b.owner);
  this.fx.release(b);
 }
 async pump(){
  if(this.disposed||this.loading)return;
  const id=this.wanted.find(k=>!this.active.has(k)&&!this.failed.has(k)&&this.blocked!==k);
  if(!id)return;
  const fx=this.fx,T=fx.T,p=this.anchors.get(id);
  const solids=fx.definitions.get(field(p,'effect'))?.filter(c=>c.kind==='renderable');
  if(!p||solids?.length!==1){this.failed.add(id);this.errors++;this.pump();return}
  const c=solids[0],owner={modelKeys:new Set(),materialKeys:new Set(),textureKeys:new Set()};
  const paths=componentRoutes(c);
  if(!this.memory.reserve(owner,paths,TERRAIN_LIMIT)){this.blocked=id;return}
  this.loading=id;
  const b={owner,c,group:new T.Group(),items:[{p,c,count:1}],meshes:[],draws:[],triangles:0};
  const current=()=>!this.disposed&&this.wanted.includes(id);
  try{
   const source=await fx.assets.acquireModel(c.asset,owner);
   if(!current())return;
   const parts=source.parts.filter(r=>!(r.resolvedVisual||fx.assets.visualFor(c.asset,r)).hidden);
   b.triangles=parts.reduce((n,r)=>n+r.drawCount/3,0);
   if(!parts.length||parts.length>64||b.triangles>500000)throw Error('Unsupported terrain mesh size');
   const [x,y,z]=point(field(p,'position')),rotation=field(p,'rotation');
   const q=new T.Quaternion(...['x','y','z','w'].map((v,i)=>field(rotation,v)??+(i===3))).normalize();
   const scale=new T.Vector3(...point(field(p,'scale')));
   const at=new T.Vector3(...c.offset).multiply(scale).applyQuaternion(q).add(new T.Vector3(x,y,z));
   const basis=fx.convert.clone().multiply(q).multiply(
    new T.Quaternion().setFromEuler(new T.Euler(...c.rotation.map(n=>n*Math.PI/180))));
   scale.multiply(new T.Vector3(...c.scale));
   const transform=new T.Matrix4().compose(at.applyQuaternion(fx.convert),basis,scale);
   // Keep just the inflated world boxes after release. The small margin
   // covers camera motion during upload and prevents reloads along edges.
   const boxes=parts.map(part=>part.bounds.box.clone().applyMatrix4(transform).expandByScalar(96));
   this.regions.set(id,boxes);
   if(!this.overlap(id)){
    this.wanted=this.wanted.filter(other=>other!==id);
    return;
   }
   await fx.prepareSolid(b,parts,current);
   if(!current())return;
   for(const mesh of b.meshes){
    mesh.setMatrixAt(0,transform);mesh.instanceMatrix.needsUpdate=true;
    mesh.computeBoundingSphere();mesh.frustumCulled=true;
   }
   b.group.name='Saved track · '+id;
   this.show(b,boxes);
   this.terrain.root.add(b.group);
   this.active.set(id,b);fx.host.dirty=true;
  }catch(error){
   if(current()){
    this.errors++;this.failed.add(id);
    console.warn('Saved track scenery unavailable',error);
   }
  }finally{
   if(this.active.get(id)!==b)this.release(b);
   this.loading=null;
   this.pump();
  }
 }
 diagnostics(){
  const visible=[...this.active.values()];
  return {sections:[...this.active.keys()],requests:this.wanted,bytes:this.memory.bytes(),
   loading:this.loading||'',errors:this.errors,limited:!!this.blocked,
   draws:visible.reduce((s,b)=>s+b.meshes.length,0),triangles:visible.reduce((s,b)=>s+b.triangles,0)};
 }
 dispose(){
  this.disposed=true;this.wanted=[];
  for(const b of this.active.values())this.release(b);
  this.active.clear();this.regions.clear();
 }
}
