import {clampMapZoom} from './view.js';

const radians=Math.PI/180,clamp=(x,a,b)=>Math.max(a,Math.min(b,x));
const finite=(x,f=0)=>Number.isFinite(Number(x))?Number(x):f;
export const ORBIT_MIN_ELEVATION=5*radians,ORBIT_MAX_ELEVATION=89.5*radians;
export const ORBIT_MIN_ZOOM=.45,ORBIT_MAX_ZOOM=32768;

// Marker size is a CSS-pixel contract. Perspective needs the depth of each
// anchor, not a single scale measured at the orbit target.
export function cameraWorldPerPixel(camera,position,height,fallback=1){
 if(!camera?.isPerspectiveCamera)return fallback;
 const e=camera.matrixWorldInverse.elements;
 const depth=-(e[2]*position.x+e[6]*position.y+e[10]*position.z+e[14]);
 return Math.max(.00001,2*Math.max(camera.near,depth)/(camera.projectionMatrix.elements[5]*Math.max(1,height)));
}

// A local inspection aid. Use actual displayed triangles and the same
// section as the picker. A leaf card, hologram, glass, liquid or proxy
// cannot trap the camera. Never move the inspection target.
export class CameraClearance{
 constructor(T){this.caster=new T.Raycaster();this.candidates=[]}
 limit(target,eye,assets,terrain,layers,selection){
  const ray=this.caster.ray,requested=target.distanceTo(eye);
  if(requested<.42||requested>160)return requested;
  ray.origin.copy(target);ray.direction.subVectors(eye,target).normalize();
  this.caster.near=.31;this.caster.far=requested+.24;
  let distance=Infinity;
  if(terrain?.voxels&&layers.has('terrain')){
   const hit=terrain.voxels.intersect(ray);
   if(hit&&hit.distance>=this.caster.near)distance=hit.distance;
  }
  if(assets?.root?.visible&&assets.streamingActive&&assets.visibilityAlpha>.95){
   const list=this.candidates;
   try{
    // The current frustum may already end on the room side of a wall.
    // Test active cells on the entire boom, including cut-off render cells.
    for(const key of assets.desiredKeys){
     const chunk=assets.chunks.get(key);
     if(!chunk||chunk.disposed)continue;
     const group=chunk.meshes,box=group.prepareRayBounds?.(assets.THREE,chunk.group,assets.renderBatcher?.transformRevision);
     if(box&&!ray.intersectsBox(box))continue;
     for(const mesh of group.staticModels??[]){
      const m=mesh.material,d=mesh.userData;
      if(!mesh.visible||!d.assetExact||!m?.visible||!m.depthWrite||m.transparent||m.opacity<.999||
         m.alphaTest>0||m.alphaMap||d.family==='vegetation'||d.family==='ground'||!layers.has(d.family))continue;
      list.push(mesh);
     }
    }
    if(list.length)for(const hit of assets.rayHits(this.caster,list)){
     if(hit.distance>=distance)break;
     if(terrain?.indoor&&!terrain.contains(hit.point.y))continue;
     const p=hit.object.userData.assetPlacements?.[hit.instanceId];
     if(selection?.stableId&&selection.stableId===p?.stableId)continue;
     distance=hit.distance;break;
    }
   }finally{list.length=0}
  }
  const margin=clamp(distance*.036,.10,.24);
  return Math.min(requested,Math.max(.22,distance-margin));
 }
}

export class MapCameraRig{
 constructor(THREE,{heightAt=()=>0,surfaceTop=null}={}){
  this.surfaceTop=surfaceTop;
  this.clearance=null;this.constrained=false;this.eyeFraction=1;
  this.T=THREE;this.heightAt=heightAt;this.mode='map';this.zoom=1;this.width=1;this.height=1;
  this.target=new THREE.Vector3();this.focusHeight=null;this.heading=0;this.elevation=55*radians;
  this.map=new THREE.OrthographicCamera(-1000,1000,700,-700,.1,12000);
  this.map.position.set(0,4500,0);this.map.up.set(0,0,-1);this.map.lookAt(0,0,0);
  this.orbit=new THREE.PerspectiveCamera(45,1,.1,24000);
  this.raycaster=new THREE.Raycaster();this.plane=new THREE.Plane(new THREE.Vector3(0,1,0),0);
  this.frustum=new THREE.Frustum();this.matrix=new THREE.Matrix4();this.box=new THREE.Box3();
  this.world={x0:-4608,x1:4608,y0:-3584,y1:3584};this.revision=0;
 }
 clampZoom(value){return this.mode==='3d'?clamp(finite(value,1),ORBIT_MIN_ZOOM,ORBIT_MAX_ZOOM):clampMapZoom(value)}
 get camera(){return this.mode==='3d'?this.orbit:this.map}
 get center(){return this.mode==='map'?{x:this.map.position.x,y:-this.map.position.z}:{x:this.target.x,y:-this.target.z}}
 ground(x,y){return finite(this.heightAt(x,y))}
 setWorld(bounds){if(bounds&&['x0','x1','y0','y1'].every(k=>Number.isFinite(bounds[k])))this.world={...bounds}}
 setCenter(x,y,z=null){
  x=finite(x,this.center.x);y=finite(y,this.center.y);
  this.map.position.x=x;this.map.position.z=-y;
  // Only an explicit object/coordinate height pins the pivot above terrain.
  // Keep that requested height separate from temporary terrain clearance.
  this.focusHeight=z==null?null:finite(z);
  this.target.set(x,this.focusHeight??this.ground(x,y),-y);
  this.sync();
 }
 setMode(mode){
  if(!['map','3d'].includes(mode)||mode===this.mode)return false;
  this.focusHeight=null;
  if(mode==='3d')this.target.set(this.map.position.x,this.ground(this.map.position.x,-this.map.position.z),this.map.position.z);
  else{this.map.position.x=this.target.x;this.map.position.z=this.target.z}
  this.mode=mode;this.zoom=this.clampZoom(this.zoom);this.sync();return true;
 }
 resize(width,height,zoom=this.zoom){this.width=Math.max(1,width);this.height=Math.max(1,height);this.zoom=this.clampZoom(zoom);this.sync()}
 sync(){
  const span=4200/this.zoom,aspect=this.width/this.height;
  this.map.left=-span*aspect;this.map.right=span*aspect;this.map.top=span;this.map.bottom=-span;
  this.map.updateProjectionMatrix();this.map.updateMatrixWorld(true);
  this.constrained=false;this.eyeFraction=1;
  if(this.mode==='3d'){
   this.target.x=clamp(this.target.x,this.world.x0,this.world.x1);
   this.target.z=clamp(this.target.z,-this.world.y1,-this.world.y0);
   const ground=this.ground(this.target.x,-this.target.z);
   // Elevation pins remain explicit. Free movement on an outdoor solid
   // follows its actual surface and releases it on leaving the footprint.
   this.target.y=this.focusHeight==null?
    (!this.indoor&&this.surfaceTop?this.surfaceTop(this.target.x,-this.target.z,ground):ground):
    this.indoor?this.focusHeight:Math.max(this.focusHeight,ground);
   const distance=span/Math.tan(this.orbit.fov*radians/2),horizontal=distance*Math.cos(this.elevation);
   this.orbit.position.set(this.target.x+Math.sin(this.heading)*horizontal,this.target.y+distance*Math.sin(this.elevation),this.target.z+Math.cos(this.heading)*horizontal);
   // Keep the eye and the complete orbit boom above the reconstructed surface.
   // Raising the eye preserves the chosen target even beside steep cliffs.
   let lift=0;const clearance=Math.min(1.5,distance*.08),probe=Math.min(4,distance*.05),steps=Math.min(192,Math.max(8,Math.ceil(horizontal/4)));
   for(let i=1;!this.indoor&&i<=steps;i++){
    const t=i/steps,x=this.target.x+(this.orbit.position.x-this.target.x)*t,z=this.target.z+(this.orbit.position.z-this.target.z)*t;
    const y=this.target.y+(this.orbit.position.y-this.target.y)*t;
    const ground=Math.max(this.ground(x,-z),this.ground(x-probe,-z),this.ground(x+probe,-z),this.ground(x,-z-probe),this.ground(x,-z+probe));
    // Taper clearance toward the target so shallow angles remain possible.
    lift=Math.max(lift,(ground+Math.min(clearance,distance*t*.06)-y)/t);
   }
   this.orbit.position.y+=Math.max(0,lift);
   if(this.clearance){
    const eye=this.orbit.position,wanted=eye.distanceTo(this.target),safe=this.clearance(this.target,eye);
    if(Number.isFinite(safe)&&safe>0&&safe<wanted){
     this.eyeFraction=safe/wanted;this.constrained=true;
     eye.lerp(this.target,1-this.eyeFraction);
    }
   }
   const eyeDistance=distance*this.eyeFraction;
   // Allocate depth precision to the view scale. A tiny fixed near plane
   // quantizes centimetre-separated shores/decals to the same depth in 3D.
   this.orbit.aspect=aspect;this.orbit.near=clamp(eyeDistance/64*Math.min(1,eyeDistance/4),.002,64);this.orbit.far=Math.max(24000,distance*3);
   this.orbit.lookAt(this.target);this.orbit.updateProjectionMatrix();this.orbit.updateMatrixWorld(true);
  }
  this.frustum.setFromProjectionMatrix(this.matrix.multiplyMatrices(this.camera.projectionMatrix,this.camera.matrixWorldInverse));
  this.revision++;
 }
 orbitBy(dx,dy){
  if(this.mode!=='3d')return;
  this.heading=(this.heading-dx*.006)%(2*Math.PI);
  this.elevation=clamp(this.elevation+dy*.005,ORBIT_MIN_ELEVATION,ORBIT_MAX_ELEVATION);this.sync();
 }
 resetHeading(){this.heading=0;this.sync()}
 // Screen-horizontal and horizontal-ground vertical motion stay well defined
 // even when the pointer crosses a building or an unloaded terrain boundary.
 panPixels(dx,dy){
  if(!dx&&!dy)return;
  const per=8400/this.zoom/this.height*this.eyeFraction,c=this.center;
  if(this.mode==='map'){this.setCenter(c.x-dx*per,c.y+dy*per);return}
  const x=-dx*per,z=-dy*per/Math.max(.3,Math.sin(this.elevation));
  // Moving away from a focused object resumes terrain-following navigation.
  this.setCenter(c.x+x*Math.cos(this.heading)+z*Math.sin(this.heading),c.y+x*Math.sin(this.heading)-z*Math.cos(this.heading));
 }
 ray(nx,ny){this.raycaster.setFromCamera({x:nx,y:ny},this.camera);return this.raycaster.ray}
 groundAt(nx,ny,{surface=true}={}){
  const ray=this.ray(nx,ny),T=this.T;
  if(this.indoor){
   // An indoor view is a horizontal section, not a height map. A fixed
   // inspection plane keeps zoom stable across shafts and overhead roofs.
   this.plane.constant=-(this.mode==='3d'?this.target.y:this.indoor.planeZ);
   const p=ray.intersectPlane(this.plane,new T.Vector3());this.plane.constant=0;
   return p;
  }
  if(this.mode==='map'){
   const p=ray.intersectPlane(this.plane,new T.Vector3());if(p&&surface)p.y=this.ground(p.x,-p.z);return p;
  }
  if(ray.direction.y>=-.00001)return null;
  if(!surface){this.plane.constant=-this.target.y;const p=ray.intersectPlane(this.plane,new T.Vector3());this.plane.constant=0;return p}
  // March the height field, then bisect the first crossing. Unlike a fixed
  // ground plane this correctly locates a hillside under an angled cursor.
  const limit=Math.min(this.orbit.far,Math.max(2048,4200/this.zoom*12)),point=new T.Vector3();
  let previous=0;
  for(let i=1;i<=192;i++){
   const distance=limit*(i/192)**2;ray.at(distance,point);
   if(point.y<=this.ground(point.x,-point.z)){
    let lo=previous,hi=distance;for(let j=0;j<16;j++){const mid=(lo+hi)/2;ray.at(mid,point);if(point.y>this.ground(point.x,-point.z))lo=mid;else hi=mid}
    return ray.at((lo+hi)/2,new T.Vector3());
   }
   previous=distance;
  }
  return null;
 }
 zoomAt(nx,ny,factor){
  // Zoom around the inspection plane for an elevated object; intersecting the
  // ground beneath it would pull the focus away, especially at shallow tilt.
  const surface=this.mode==='3d'&&this.focusHeight==null;
  const before=this.groundAt(nx,ny,{surface}),old=this.zoom;
  // A wheel-in while shortened should move closer on the first step.
  this.zoom=this.clampZoom(this.zoom*finite(factor,1)/(factor>1?this.eyeFraction:1));if(old===this.zoom)return;this.sync();
  const after=this.groundAt(nx,ny,{surface});
  if(before&&after){const c=this.center;this.setCenter(c.x+before.x-after.x,c.y-before.z+after.z,this.mode==='3d'?this.focusHeight:null)}
 }
 frame(position,bounds={x:4,y:4,z:4}){
  this.setCenter(position.x,position.y,position.z);
  if(this.mode==='3d'){
   const radius=Math.max(.05,Math.hypot(bounds.x||0,bounds.y||0,bounds.z||0)/2),halfAngle=Math.atan(Math.tan(this.orbit.fov*radians/2)*Math.min(1,this.width/this.height));
   this.zoom=this.clampZoom(4200/(radius*1.2/Math.sin(halfAngle)*Math.tan(this.orbit.fov*radians/2)));
   this.sync();
  }
 }
 worldPerPixel(position=this.target){return cameraWorldPerPixel(this.camera,position,this.height,8400/this.zoom/this.height)}
 view(){
  const c=this.center,span=4200/this.zoom,aspect=this.width/this.height;
  if(this.mode==='map')return{perspective:false,bounds:{x0:c.x-span*aspect-100,x1:c.x+span*aspect+100,y0:c.y-span-100,y1:c.y+span+100},center:c};
  // Distant terrain is always present. Full asset detail is a bounded near
  // field, not the enormous AABB of the complete horizon. The projection
  // test below rejects offscreen cells without a per-object scene traversal.
  const radius=clamp(span*3,256,1800),bounds={x0:Math.max(this.world.x0,c.x-radius),x1:Math.min(this.world.x1,c.x+radius),y0:Math.max(this.world.y0,c.y-radius),y1:Math.min(this.world.y1,c.y+radius)};
  return{perspective:true,bounds,center:c,camera:this.camera,height:this.height,
   intersects:(x0,y0,x1,y1,minimum=this.world.z0??-128,maximum=this.world.z1??400)=>{
    this.box.min.set(x0,minimum,-y1);this.box.max.set(x1,maximum,-y0);return this.frustum.intersectsBox(this.box);
   },zoomAt:(x,y,z)=>clampMapZoom(8400/(this.worldPerPixel(new this.T.Vector3(x,z,-y))*this.height))};
 }
}
