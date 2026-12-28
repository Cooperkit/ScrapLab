import {VoxelSurface} from './voxel-surface.js';

const clamp=(n,min,max)=>Math.min(max,Math.max(min,n));
export const SECTION_MODES=['Cutaway','Slice','Full','Survey'];
export function toMapPoint(p){
 return p&&[p.X??p.x,p.Y??p.y,p.Z??p.z].every(Number.isFinite)?
  {x:p.X??p.x,y:p.Y??p.y,z:p.Z??p.z}:null;
}

// A placed source has already applied size, orientation and the part's
// installed origin in its instance matrices. Clip only when every transformed
// bounding box is outside. Mixed-height sources keep the exact shader cut.
const spans=new WeakMap();
function outsideSection(object,planes){
 if(!object.userData?.assetStaticPlacement||!object.isInstancedMesh||object.matrixAutoUpdate||
    object.morphTexture||!object.count||object.isSkinnedMesh)return false;
 const g=object.geometry,b=g.boundingBox,mat=object.instanceMatrix,world=object.matrixWorld.elements;
 const stamp=g.scraplabSectionBounds;
 if(stamp&&(stamp.pos!==g.attributes.position||stamp.v!==stamp.pos.version||stamp.index!==g.index||
    stamp.iv!==g.index?.version||stamp.box!==b||stamp.start!==g.drawRange.start||stamp.count!==g.drawRange.count))return false;
 if(!b||(!stamp&&g.attributes.position?.version!==0)||!mat?.array||mat.itemSize!==16||
    world[1]!==0||world[5]!==1||world[9]!==0||world[13]!==0||world[15]!==1)return false;
 let record=spans.get(object);
 if(!record||record.g!==g||record.box!==b||record.mat!==mat||record.data!==mat.array||
    record.version!==mat.version||record.count!==object.count){
  const a=mat.array,lo=b.min,hi=b.max;
  let low=Infinity,high=-Infinity;
  for(let i=0;i<object.count*16;i+=16){
   const x=a[i+1],y=a[i+5],z=a[i+9],p=a[i+13];
   low=Math.min(low,p+x*(x<0?hi.x:lo.x)+y*(y<0?hi.y:lo.y)+z*(z<0?hi.z:lo.z));
   high=Math.max(high,p+x*(x>0?hi.x:lo.x)+y*(y>0?hi.y:lo.y)+z*(z>0?hi.z:lo.z));
  }
  if(!(high>=low)||!Number.isFinite(low+high))return false;
  record={g,box:b,mat,data:mat.array,count:object.count,version:mat.version,low,high};
  spans.set(object,record);
 }
 // Leave a small margin for cancellation in single-precision clip space.
 return record.low>planes[0].constant+.03||record.high<-planes[1].constant-.03;
}

// Install before the overhead-material selector. Temporary planes only apply
// to final depth-tested world draws, including custom effects. Overlays are
// filtered by their saved anchor, never by the billboard's display offset.
export function installWorldSections(renderer){
 const direct=renderer.renderBufferDirect;
 const sectioned=renderer.scraplabSectioned=(m,object)=>m.depthTest&&!m.clippingPlanes&&
  !object.userData?.layer&&(!m.isShaderMaterial||m.clipping);
 renderer.scraplabHiddenBySection=(m,o)=>renderer.worldPlanes&&sectioned(m,o)&&outsideSection(o,renderer.worldPlanes);
 renderer.renderBufferDirect=function(camera,scene,g,m,object,group){
  if(!this.worldPlanes||!sectioned(m,object))return direct.call(this,camera,scene,g,m,object,group);
  if(outsideSection(object,this.worldPlanes))return;
  const old=m.clippingPlanes,range=g.scraplabVoxelRange;
  m.clippingPlanes=this.worldPlanes;
  try{
   if(!range)return direct.call(this,camera,scene,g,m,object,group);
   // Only narrow the sectioned draw. Raycasts, captures and other passes
   // still own the original complete geometry.
   const [upper,lower]=this.worldPlanes;
   if(upper?.normal?.y!==-1||upper.normal.x||upper.normal.z||lower?.normal?.y!==1||
      lower.normal.x||lower.normal.z||upper.constant>range.high||-lower.constant<range.low)
    return direct.call(this,camera,scene,g,m,object,group);
   const {start,count}=g.drawRange;
   g.setDrawRange(range.first,range.count);
   try{return direct.call(this,camera,scene,g,m,object,group)}
   finally{g.setDrawRange(start,count)}
  }finally{m.clippingPlanes=old}
 };
}
export function activateSection(renderer,indoor){
 renderer.worldPlanes=indoor?.planes||null;
 renderer.localClippingEnabled=!!renderer.worldPlanes;
}

export class IndoorTerrain {
 constructor(T,parent,api,def,info,state,arrival){
  this.indoor=true;this.THREE=T;this.parent=parent;this.api=api;
  this.def=def;this.info=info;
  this.root=new T.Group();this.root.name=def.Name;this.root.matrixAutoUpdate=false;parent.add(this.root);
  this.byCell=new Map();this.cells=[];this.closeProfileRevision=0;this.basemapReady=false;
  this.exact=!!info.Field?.Chunks;this.sampled=this.exact;
  this.mode='INTERIOR';this.status=()=>{};
  const v=this.extent=info.View;
  this.entrance=toMapPoint(v.Entrance);
  this.home={x:(v.XMin+v.XMax)/2,y:(v.YMin+v.YMax)/2,z:v.FocusZ};
  this.offset=def.Kind==='warehouse'?3.25:def.Kind==='dungeon'?3.75:6;
  this.planes=[new T.Plane(new T.Vector3(0,-1,0),0),new T.Plane(new T.Vector3(0,1,0),0)];
  this.minimum=Math.floor(v.ZMin);
  this.maximum=Math.ceil(v.ZMax);
  this.overview=toMapPoint(v.Overview);
  this.arrive(state,arrival);
 }
 arrive(state,arrival){
  const def=this.def;
  this.section=SECTION_MODES.includes(state?.section)?state.section:def.Kind==='arena'||def.Kind==='other'?'Full':'Cutaway';
  this.focus=arrival||state?.center||this.overview||this.entrance||this.home;
  if(!arrival&&state?.section==='Full'&&Number.isFinite(state.planeZ))this.focus={...this.focus,z:state.planeZ};
  this.setSection(this.section,arrival?arrival.z+this.offset:state?.height??this.focus.z+this.offset);
 }
 bindCells(snapshot,world){
  this.world=world;this.cells=snapshot.TerrainCells||[];
  for(const c of this.cells)this.byCell.set(c.X+','+c.Y,c);
 }
 async build({signal}){
  if(!this.exact)return;
  const mesh=this.voxels=new VoxelSurface(this.THREE,this.root,this.api,this.info,this.focus);
  await mesh.build(signal);
  signal.throwIfAborted();
  this.surface=mesh.group;
  this.minimum=Math.min(this.minimum,mesh.field.min-1);
  this.maximum=Math.max(this.maximum,mesh.field.max+1);
  this.setSection(this.section,this.height);
 }
 setSection(mode,value){
  this.section=SECTION_MODES.includes(mode)?mode:'Cutaway';
  this.height=clamp(Number.isFinite(value)?Math.round(value*4)/4:this.extent.FocusZ+this.offset,this.minimum,this.maximum);
  this.high=mode==='Full'?Infinity:this.height;
  this.low=mode==='Slice'||mode==='Survey'?this.height-Math.max(7,this.offset*2):-Infinity;
  this.planes[0].constant=Math.min(this.high,100000);
  this.planes[1].constant=Math.min(-this.low,100000);
  this.voxels?.cut(this.low,this.high);
  this.voxels?.surveyAt?.(mode==='Survey'?this.high:null);
  this.planeZ=this.section==='Full'?this.focus.z:this.height-this.offset;
  this.closeProfileRevision++;
 }
 get startHeight(){return (this.overview||this.entrance||this.home).z+this.offset}
 get chunkCount(){return this.voxels?.group.children.length??this.extent.Track?.Sections?.length??this.extent.Sections}
 get chunkLabel(){
  if(this.voxels)return 'VOXEL MESHES';
  const type=this.extent.Track?'TRACK':'INTERIOR';
  return type+(this.chunkCount===1?' SECTION':' SECTIONS');
 }
 // Height following for the orbit has a local search radius. A void in
 // an upper gallery must not drag the camera to a tunnel 80 m below.
 heightAt(x,y){
  const f=this.voxels?.field;
  const z=this.planeZ;
  if(!f||!this.root.visible)return z;
  const floor=f.floor(x,y,Math.min(this.high,z+this.offset),Math.max(this.low-1,z-6));
  return floor??z;
 }
 contains(z){return z>=this.low-.001&&z<=this.high+.001}
 landing(p,id){
  if(!p)return null;
  return this.extent.Landings?.find(entry=>{
   if(id&&id!==entry.Id)return false;
   const q=toMapPoint(entry.Position);
   return q&&Number.isFinite(entry.Height)&&Math.hypot(p.x-q.x,p.y-q.y,p.z-q.z)<.01;
  })??null;
 }
 // The trigger at the bottom of a chute is still the selectable entity.
 // Only the viewing plane and the orbit pivot use the room above it.
 sight(p,landing){
  return landing?.Kind==='chute'?{...p,z:landing.Height}:p;
 }
 reveal(p,force=false,landing=null){
  if(!p||!Number.isFinite(p.z))return false;
  if(!force&&this.contains(p.z)&&p.z>this.high-2*this.offset)return false;
  this.focus=this.sight(p,landing);
  if(this.section==='Full'){this.planeZ=this.focus.z;return false}
  const mode=this.section==='Survey'||landing?.Kind==='chute'?'Cutaway':this.section;
  const high=landing?.Kind==='lift'?landing.Height-.5:
   landing?.Kind==='emergency'?landing.Height+.25:this.focus.z+this.offset;
  this.setSection(mode,high);
  return true;
 }
 // Interior placements have no baked owner to crossfade against.
 closeBlend(){return 1}
 setVisible(visible,bounds,zoom,view){
  this.root.visible=visible;
  if(view?.center)this.voxels?.refocus({...view.center,z:this.planeZ});
 }
 cellAt(x,y){return this.byCell.get(Math.floor(x/64)+','+Math.floor(y/64))}
 describe(cell){
  const x=cell.X,y=cell.Y;
  return {stableId:'interior:'+this.def.Id+':'+x+':'+y,layer:'terrain',name:this.def.Name.toUpperCase()+' CELL',
   family:'INTERIOR',subtype:'SAVED WORLD',uuid:cell.TileUuid||'',worldId:this.def.Id,cellX:x,cellY:y,
   position:{x:(x+.5)*64,y:(y+.5)*64,z:this.planeZ},rotation:{x:0,y:0,z:0,w:1},bounds:{x:64,y:64,z:1},
   lifecycle:'SAVED WORLD',source:this.extent.Coverage,confidence:'WORLD COORDINATES',
   description:'This cell belongs to '+this.def.Name+'. Heights are relative to this world.'};
 }
 cycleMode(){}
 applyMode(){}
 diagnostics(){
  const v=this.voxels?.diagnostics();
  return {indoor:true,world:this.def.Id,voxel:v,section:this.section,height:this.height,lower:this.low};
 }
 dispose(){this.voxels?.dispose();this.root.removeFromParent();this.root.clear()}
}
